using System.ComponentModel.DataAnnotations;

namespace Asistencia.Application;

public sealed record ConsultaEquipo(
    [Range(1, int.MaxValue)] int? SitioId,
    [Range(1, int.MaxValue)] int? EmpleadoId,
    DateOnly? Fecha,
    [Range(1, int.MaxValue)] int Page = 1,
    [Range(1, 100)] int PageSize = 20);

public sealed record MarcaEquipo(int EmpleadoId, string Empleado, string Sitio, MarcaResumen Marca);
public sealed record PaginaEquipo(IReadOnlyList<MarcaEquipo> Items, int Page, int PageSize, int Total);
public sealed record EmpleadoReporte(int Id, string Nombre);
public sealed record ResumenEmpleado(int EmpleadoId, string Empleado, double HorasTrabajadas, int LlegadasTarde, int FueraDeZona);

public sealed record AsistenciaDiaria(int EmpleadoId, string Empleado, DateOnly Fecha, int Entradas, int Salidas,
    double HorasTrabajadas, int LlegadasTarde, int FueraDeZona);

public interface ISupervisorRepository
{
    Task<PaginaEquipo> EquipoAsync(ConsultaEquipo consulta, RangoHistorial rango, CancellationToken ct);
    Task<IReadOnlyList<EmpleadoReporte>> EmpleadosAsync(CancellationToken ct);
    Task<IReadOnlyList<MarcaEquipo>> MarcasReporteAsync(RangoHistorial rango, CancellationToken ct);
}

public sealed class SupervisorService(ISupervisorRepository repositorio)
{
    public Task<PaginaEquipo> EquipoAsync(ConsultaEquipo consulta, CancellationToken ct)
    {
        if (consulta.Page < 1 || consulta.PageSize is < 1 or > 100
            || (long)(consulta.Page - 1) * consulta.PageSize > int.MaxValue)
            throw new ArgumentException("La página o el tamaño de página no son válidos.");

        var fecha = consulta.Fecha?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        return repositorio.EquipoAsync(consulta, RangoHistorial.Interpretar(fecha, fecha), ct);
    }

    public async Task<IReadOnlyList<ResumenEmpleado>> ReporteAsync(DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        var rango = PeriodoReporte(desde, hasta);
        var marcas = (await repositorio.MarcasReporteAsync(rango, ct)).ToLookup(item => item.EmpleadoId, item => item.Marca);
        return (await repositorio.EmpleadosAsync(ct)).Select(empleado =>
        {
            var registro = marcas[empleado.Id];
            var horas = registro.GroupBy(marca => Asistencia.Domain.HoraHonduras.Local(marca.FechaHoraDispositivo).Date)
                .Sum(HistorialService.CalcularHoras);
            return new ResumenEmpleado(empleado.Id, empleado.Nombre, horas,
                registro.Count(marca => marca.LlegadaTarde), registro.Count(marca => !marca.DentroGeocerca));
        }).ToArray();
    }

    public async Task<IReadOnlyList<AsistenciaDiaria>> ReporteDiarioAsync(DateOnly desde, DateOnly hasta, CancellationToken ct)
    {
        var rango = PeriodoReporte(desde, hasta);
        var marcas = await repositorio.MarcasReporteAsync(rango, ct);
        return marcas.GroupBy(item => new
            {
                item.EmpleadoId, item.Empleado,
                Fecha = DateOnly.FromDateTime(Asistencia.Domain.HoraHonduras.Local(item.Marca.FechaHoraDispositivo))
            })
            .OrderBy(grupo => grupo.Key.Empleado, StringComparer.OrdinalIgnoreCase)
            .ThenBy(grupo => grupo.Key.EmpleadoId)
            .ThenBy(grupo => grupo.Key.Fecha)
            .Select(grupo =>
            {
                var registros = grupo.Select(item => item.Marca).ToArray();
                return new AsistenciaDiaria(grupo.Key.EmpleadoId, grupo.Key.Empleado, grupo.Key.Fecha,
                    registros.Count(marca => marca.Tipo == Asistencia.Domain.TipoMarcacion.Entrada),
                    registros.Count(marca => marca.Tipo == Asistencia.Domain.TipoMarcacion.Salida),
                    HistorialService.CalcularHoras(registros),
                    registros.Count(marca => marca.LlegadaTarde),
                    registros.Count(marca => !marca.DentroGeocerca));
            }).ToArray();
    }

    private static RangoHistorial PeriodoReporte(DateOnly desde, DateOnly hasta)
    {
        if (desde > hasta || hasta == DateOnly.MaxValue)
            throw new ArgumentException("Usa un rango de fechas válido, con la fecha inicial anterior o igual a la final.");

        var formato = System.Globalization.CultureInfo.InvariantCulture;
        return RangoHistorial.Interpretar(desde.ToString("yyyy-MM-dd", formato), hasta.ToString("yyyy-MM-dd", formato));
    }
}
