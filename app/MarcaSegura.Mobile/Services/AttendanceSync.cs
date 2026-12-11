using Asistencia.Application;
using Asistencia.Domain;
using System.Net;
using System.Text.Json;

namespace MarcaSegura.Mobile.Services;

public sealed class AttendanceSync(ApiClient api, AttendanceStore store, SessionState session, IConnectivity connectivity)
{
    private readonly SemaphoreSlim gate = new(1);
    public event Action<int, int>? Completed;

    public async Task<string> RunAsync()
    {
        var active = session.Current;
        if (active?.Profile.Rol != Rol.Empleado)
            return "Inicia sesión como empleado para sincronizar.";

        if (connectivity.NetworkAccess != NetworkAccess.Internet)
            return "Sin Internet. Las marcaciones pendientes siguen guardadas.";

        int sent = 0, rejected = 0;
        await gate.WaitAsync();
        try
        {
            if (session.Current?.Login.Token != active.Login.Token)
                return "La sesión cambió. Vuelve a intentar.";

            var owner = active.Profile.Id;
            var token = active.Login.Token;
            var queue = (await store.ReadAsync(owner))
                .Where(row => row.EstadoSync == EstadoSync.PendienteCrear).OrderBy(row => row.Sequence);
            foreach (var candidate in queue)
            {
                if (session.Current?.Login.Token != token)
                    break;

                var row = await store.AcquireAsync(owner, candidate.MarkId, () => ReferenceEquals(session.Current, active));
                if (row is null || !ReferenceEquals(session.Current, active))
                    continue;

                try
                {
                    var request = JsonSerializer.Deserialize<CrearMarcacionRequest>(row.Payload!, ApiClient.Json)!;
                    MarcacionDetalle mark;
                    try { mark = await api.CreateAsync(token, request); }
                    catch (ApiException ex) when (ex.Status == HttpStatusCode.Conflict)
                    {
                        // A conflict only acknowledges delivery if the employee can retrieve this exact ID.
                        try { mark = await api.DetailAsync(token, row.MarkId); }
                        catch (ApiException lookup) when (lookup.Status == HttpStatusCode.NotFound)
                        {
                            if (await store.RejectAsync(row, ex.Message,
                                preservePayload: ex.BusinessCode is "sitio_no_disponible" or "sitio_inactivo"))
                                rejected++;
                            continue;
                        }
                    }

                    if (mark.Id != row.MarkId || mark.EmpleadoId != owner)
                        throw new InvalidOperationException("La API devolvió una marcación distinta a la enviada.");

                    await store.MergeAsync(owner, [ToSummary(mark)], false);
                    sent++;
                }
                catch (ApiException ex) when (ex.Status is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge)
                {
                    if (await store.RejectAsync(row, ex.Message))
                        rejected++;
                }
            }

            if (session.Current?.Login.Token != token)
                return "La sesión cambió. Vuelve a iniciar sesión.";

            var days = await api.HistoryAsync(token, await store.SinceAsync(owner));
            await store.MergeAsync(owner, days.SelectMany(day => day.Marcaciones).ToArray(), true);
            return $"Historial actualizado. Enviadas: {sent}. Rechazadas: {rejected}.";
        }
        catch (Exception ex) when (Feedback.IsTemporary(ex))
        {
            return $"Sincronización interrumpida. Enviadas: {sent}. Rechazadas: {rejected}. Los envíos pendientes se conservan.";
        }
        finally
        {
            gate.Release();
            if (sent + rejected > 0)
                Completed?.Invoke(sent, rejected);
        }
    }

    private static MarcaResumen ToSummary(MarcacionDetalle mark) =>
        new(mark.Id, mark.SitioId, mark.Tipo, mark.FechaHoraDispositivo, mark.FechaHoraServidor,
            mark.Latitud, mark.Longitud, mark.PrecisionMetros, mark.DistanciaSitioM, mark.DentroGeocerca,
            mark.LlegadaTarde, mark.Observacion);
}
