using Asistencia.Application;
using Asistencia.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.ViewModels;

public sealed partial class ConfirmationModel(
    SessionState session, AttendanceStore store, AttendanceSync sync, IDeviceCapture device,
    Navigation navigation, IAttendanceConfirmation biometric) : ScreenModel, IQueryAttributable
{
    private SitioResponse? site;
    private TipoMarcacion type;
    private byte[]? photo;
    private bool saved;

    [ObservableProperty] private string title = "";
    [ObservableProperty] private ImageSource? preview;
    [ObservableProperty] private string positionText = "";
    [ObservableProperty] private string observation = "";
    [ObservableProperty] private bool hasPhoto;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue("site", out var value) || value is not SitioResponse assigned
            || !query.TryGetValue("type", out var kind) || kind is not TipoMarcacion markType)
            return;
        site = assigned;
        type = markType;
        Title = type == TipoMarcacion.Entrada ? "Confirmar entrada" : "Confirmar salida";
        saved = false;
        photo = null;
        Preview = null;
        HasPhoto = false;
        Observation = "";
        PositionText = "";
        LocationDiagnostic = "";
    }

    [RelayCommand]
    private Task LocateAsync() => RunAsync(async () => { await ReadPositionAsync(); });

    private async Task<Position> ReadPositionAsync()
    {
        PositionText = "";
        LocationDiagnostic = "";
        var point = await device.LocateAsync(site ?? throw new InvalidOperationException("El sitio asignado no está disponible."),
            value => LocationDiagnostic = value);
        PositionText = $"{(point.Inside ? "Dentro" : "Fuera")} · Distancia {point.Distance:N0} m · Precisión {point.Accuracy:N0} m";
        return point;
    }

    [RelayCommand]
    private Task PhotoAsync() => RunAsync(async () =>
    {
        if (saved)
            return;
        RequireActiveSite();
        var captured = await device.CaptureAsync();
        if (captured is null)
        {
            Message = "Captura cancelada.";
            return;
        }
        photo = captured;
        Preview = ImageSource.FromStream(() => new MemoryStream(captured, writable: false));
        HasPhoto = true;
        await ReadPositionAsync();
    });

    [RelayCommand]
    private Task ConfirmAsync() => RunAsync(async () =>
    {
        if (saved)
        {
            await navigation.BackAsync();
            return;
        }

        var active = RequireActiveSite();
        if (photo is null || site is null)
            throw new InvalidOperationException("La marcación requiere una selfie y el sitio asignado.");

        var point = await ReadPositionAsync();
        var observation = AttendanceStore.ValidateObservation(Observation, point.Inside);
        if (biometric.IsRequired && await biometric.ConfirmAsync() is var confirmation
            && confirmation != AttendanceConfirmationResult.Confirmed)
        {
            Message = confirmation switch
            {
                AttendanceConfirmationResult.Cancelled => "Confirmación biométrica cancelada.",
                AttendanceConfirmationResult.Rejected => "La huella no se reconoció. Inténtalo nuevamente.",
                AttendanceConfirmationResult.NotEnrolled => "Registra una huella en los ajustes de Android.",
                AttendanceConfirmationResult.Locked => "Android bloqueó temporalmente la biometría. Desbloquea el teléfono y vuelve a intentar.",
                AttendanceConfirmationResult.Unavailable => "La biometría segura no está disponible en este dispositivo.",
                _ => "No fue posible verificar tu huella."
            };
            return;
        }
        if (session.Current?.Login.Token != active.Login.Token)
            throw new InvalidOperationException("Tu sesión cambió. Vuelve a iniciar sesión.");

        var now = DateTime.UtcNow;
        if (active.Login.Vencimiento <= now)
        {
            await session.EndAsync(active.Login.Token);
            return;
        }
        if (await store.NextTypeAsync(active.Profile.Id, now) != type)
            throw new InvalidOperationException("Cambió el tipo de marcación de la jornada. Regresa a Marcar y vuelve a intentarlo.");
        var id = Guid.NewGuid();
        var request = new CrearMarcacionRequest
        {
            Id = id, SitioId = site.Id, Tipo = type, FechaHoraDispositivo = now,
            Latitud = point.Location.Latitude, Longitud = point.Location.Longitude,
            PrecisionMetros = point.Accuracy, IsFromMockProvider = point.Location.IsFromMockProvider,
            SelfieBase64 = Convert.ToBase64String(photo), Observacion = observation
        };
        var late = type == TipoMarcacion.Entrada &&
            HoraHonduras.Local(now).TimeOfDay > site.HoraEntrada.ToTimeSpan() + TimeSpan.FromMinutes(site.ToleranciaMin);
        await store.AddAsync(active.Profile.Id, request, new MarcaResumen(id, site.Id, type, now, default,
            point.Location.Latitude, point.Location.Longitude, point.Accuracy,
            (int)Math.Round(point.Distance), point.Inside, late, request.Observacion),
            () => ReferenceEquals(session.Current, active) && active.Profile.SitioAsignado is { Activo: true });
        saved = true;
        photo = null;
        Preview = null;
        HasPhoto = false;

        try { await sync.RunAsync(); }
        catch (ApiException ex) when (ex.Status == System.Net.HttpStatusCode.Unauthorized) { return; }

        if (!ReferenceEquals(session.Current, active))
            return;
        var row = (await store.ReadAsync(active.Profile.Id)).SingleOrDefault(item => item.MarkId == id);
        if (row is null)
            return;
        Message = row.EstadoSync switch
        {
            EstadoSync.Sincronizado => "Marcación registrada.",
            EstadoSync.Rechazado => row.Error ?? "La API rechazó la marcación.",
            _ => "Marcación guardada en el teléfono. Pendiente de sincronizar."
        };
        if (row.EstadoSync == EstadoSync.Rechazado && Shell.Current?.CurrentPage is Page page)
            await page.DisplayAlertAsync("Resultado de la marcación", Message, "Aceptar");
        else
            await Feedback.ToastAsync(Message);
        if (session.Current?.Login.Token == active.Login.Token)
            await navigation.BackAsync();
    });

    private Session RequireActiveSite()
    {
        if (session.Current is not { } active || active.Profile.SitioAsignado is not { Activo: true } assigned
            || assigned.Id != site?.Id || !site.Activo)
            throw new InvalidOperationException("El sitio asignado no está activo para registrar asistencia.");
        return active;
    }
}
