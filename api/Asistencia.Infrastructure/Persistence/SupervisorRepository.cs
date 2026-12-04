using Asistencia.Application;
using Asistencia.Domain;
using Microsoft.EntityFrameworkCore;

namespace Asistencia.Infrastructure.Persistence;

internal sealed class SupervisorRepository(AsistenciaDbContext db) : ISupervisorRepository
{
    public async Task<PaginaEquipo> EquipoAsync(ConsultaEquipo consulta, RangoHistorial rango, CancellationToken ct)
    {
        var query = FiltrarFechas(rango);
        if (consulta.SitioId is int sitio)
            query = query.Where(marca => marca.SitioId == sitio);
        if (consulta.EmpleadoId is int empleado)
            query = query.Where(marca => marca.EmpleadoId == empleado);

        var total = await query.CountAsync(ct);
        var page = query.OrderByDescending(marca => marca.FechaHoraDispositivo).ThenByDescending(marca => marca.Id)
            .Skip((consulta.Page - 1) * consulta.PageSize).Take(consulta.PageSize);
        return new PaginaEquipo(await Proyectar(page).ToListAsync(ct), consulta.Page, consulta.PageSize, total);
    }

    public async Task<IReadOnlyList<EmpleadoReporte>> EmpleadosAsync(CancellationToken ct) =>
        await db.Usuarios.AsNoTracking().Where(usuario => usuario.Rol == Rol.Empleado)
            .OrderBy(usuario => usuario.Nombre).ThenBy(usuario => usuario.Id)
            .Select(usuario => new EmpleadoReporte(usuario.Id, usuario.Nombre)).ToListAsync(ct);

    public async Task<IReadOnlyList<MarcaEquipo>> MarcasReporteAsync(RangoHistorial rango, CancellationToken ct) =>
        await Proyectar(FiltrarFechas(rango)).ToListAsync(ct);

    private IQueryable<Marcacion> FiltrarFechas(RangoHistorial rango)
    {
        var query = db.Marcaciones.AsNoTracking();
        if (rango.DispositivoDesde is DateTime desde)
            query = query.Where(marca => marca.FechaHoraDispositivo >= desde);
        if (rango.DispositivoHastaExclusivo is DateTime hasta)
            query = query.Where(marca => marca.FechaHoraDispositivo < hasta);
        return query;
    }

    private static IQueryable<MarcaEquipo> Proyectar(IQueryable<Marcacion> query) =>
        query.Select(m => new MarcaEquipo(m.EmpleadoId, m.Empleado.Nombre, m.Sitio.Nombre,
            new MarcaResumen(m.Id, m.SitioId, m.Tipo, m.FechaHoraDispositivo, m.FechaHoraServidor, m.Latitud,
                m.Longitud, m.PrecisionMetros, m.DistanciaSitioM, m.DentroGeocerca, m.LlegadaTarde, m.Observacion)));
}
