using Asistencia.Domain;

namespace Asistencia.Application;

public sealed class SitioService(ISitioRepository sitios)
{
    public Task<IReadOnlyList<SitioResponse>> ListarAsync(CancellationToken ct) =>
        sitios.ListarActivosAsync(ct);

    public Task<IReadOnlyList<SitioResponse>> ListarTodosAsync(CancellationToken ct) => sitios.ListarTodosAsync(ct);

    public async Task<SitioResponse?> BuscarActivoAsync(int id, CancellationToken ct)
    {
        var sitio = await sitios.BuscarPorIdAsync(id, ct);
        return sitio is { Activo: true } ? SitioResponse.De(sitio) : null;
    }

    public async Task<SitioResponse?> CrearAsync(CrearSitioRequest request, CancellationToken ct)
    {
        var sitio = Configuracion(request);
        return await sitios.CrearAsync(sitio, ct) ? SitioResponse.De(sitio) : null;
    }

    public Task<(CambioSitio Estado, SitioResponse? Sitio)> ActualizarAsync(int id, ActualizarSitioRequest request, CancellationToken ct) =>
        sitios.ActualizarAsync(id, Configuracion(request), request.Activo, ct);

    public Task<EliminacionSitio> EliminarAsync(int id, CancellationToken ct) => sitios.EliminarAsync(id, ct);

    private static Sitio Configuracion(CrearSitioRequest request) =>
        new(request.Nombre, request.Direccion, request.Latitud!.Value,
            request.Longitud!.Value, request.RadioMetros!.Value, request.HoraEntrada!.Value,
            request.HoraSalida!.Value, request.ToleranciaMin!.Value);
}
