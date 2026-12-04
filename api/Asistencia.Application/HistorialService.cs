using System.Globalization;
using Asistencia.Domain;

namespace Asistencia.Application;

// Las fechas de calendario filtran la jornada local; los instantes UTC permiten sincronizar por recepción.
public sealed record RangoHistorial(DateTime? DispositivoDesde, DateTime? DispositivoHastaExclusivo,
    DateTime? ServidorDesde, DateTime? ServidorHastaInclusivo)
{
    private static readonly string[] FormatosUtc = ["yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"];

    public static RangoHistorial Interpretar(string? desde, string? hasta)
    {
        var inicio = InterpretarLimite(desde, false);
        var fin = InterpretarLimite(hasta, true);
        if (inicio.Fecha >= fin.Fecha || inicio.Instante > fin.Instante)
            throw new ArgumentException("El límite desde debe ser anterior o igual a hasta.");

        return new(inicio.Fecha, fin.Fecha, inicio.Instante, fin.Instante);
    }

    private static (DateTime? Fecha, DateTime? Instante) InterpretarLimite(string? texto, bool hasta)
    {
        if (texto is null)
            return (null, null);

        if (DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var fecha) && fecha < DateOnly.MaxValue)
            return (HoraHonduras.InicioUtc(hasta ? fecha.AddDays(1) : fecha), null);

        if (DateTime.TryParseExact(texto, FormatosUtc, CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var instante))
            return (null, instante);

        throw new ArgumentException("Usa yyyy-MM-dd o un instante UTC ISO 8601 terminado en Z.");
    }
}

public sealed class HistorialService(IMarcacionRepository marcaciones)
{
    public async Task<IReadOnlyList<HistorialDia>> ListarAsync(int empleadoId, RangoHistorial rango, CancellationToken ct)
    {
        var visibles = await marcaciones.ListarAsync(empleadoId, rango, ct);
        if (visibles.Count == 0)
            return [];

        var porDia = visibles.GroupBy(m => DateOnly.FromDateTime(HoraHonduras.Local(m.FechaHoraDispositivo)))
            .OrderByDescending(dia => dia.Key).ToArray();
        var paraCalcular = visibles;
        if (rango.ServidorDesde.HasValue || rango.ServidorHastaInclusivo.HasValue)
        {
            // Incluye las entradas anteriores a la sincronización para calcular jornadas completas.
            paraCalcular = await marcaciones.ListarAsync(empleadoId,
                new RangoHistorial(HoraHonduras.InicioUtc(porDia[^1].Key),
                    HoraHonduras.InicioUtc(porDia[0].Key.AddDays(1)), null, null), ct);
        }

        var totales = paraCalcular.GroupBy(m => DateOnly.FromDateTime(HoraHonduras.Local(m.FechaHoraDispositivo)))
            .ToDictionary(dia => dia.Key, CalcularHoras);
        return porDia.Select(dia => new HistorialDia(dia.Key, totales.GetValueOrDefault(dia.Key),
            dia.OrderBy(m => m.FechaHoraDispositivo).ThenBy(m => m.Id).ToArray())).ToArray();
    }

    public static double CalcularHoras(IEnumerable<MarcaResumen> marcas)
    {
        DateTime? entrada = null;
        var total = TimeSpan.Zero;
        foreach (var marca in marcas.OrderBy(m => m.FechaHoraDispositivo).ThenBy(m => m.Id))
        {
            if (marca.Tipo == TipoMarcacion.Entrada)
                entrada ??= marca.FechaHoraDispositivo;
            else if (marca.Tipo == TipoMarcacion.Salida && entrada.HasValue)
            {
                total += marca.FechaHoraDispositivo - entrada.Value;
                entrada = null;
            }
        }

        return total.TotalHours;
    }
}
