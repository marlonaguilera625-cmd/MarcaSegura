using Asistencia.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.ViewModels;

public sealed partial class HomeModel(
    SessionState session, AttendanceStore store, AttendanceSync sync, IDeviceCapture device,
    Navigation navigation, AttendanceNotifications notifications) : ScreenModel
{
    [ObservableProperty] private string employee = "";
    [ObservableProperty] private string site = "";
    [ObservableProperty] private string siteAddress = "";
    [ObservableProperty] private string schedule = "";
    [ObservableProperty] private string distance = "";
    [ObservableProperty] private string clock = "";
    [ObservableProperty] private string action = "Marcar entrada";
    [ObservableProperty] private bool canMark;
    [ObservableProperty] private bool isEmployee;
    private TipoMarcacion next = TipoMarcacion.Entrada;

    public void UpdateClock() => Clock = HoraHonduras.Local(DateTime.UtcNow).ToString("HH:mm:ss");

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        CanMark = false;
        Distance = "";
        var active = session.Current;
        Employee = active is null ? "" : $"Hola, {active.Profile.Nombre}";
        IsEmployee = active?.Profile.Rol == Rol.Empleado;
        Site = active?.Profile.SitioAsignado?.Nombre ?? "Sin sitio asignado";
        SiteAddress = active?.Profile.SitioAsignado?.Direccion ?? "";
        Schedule = active?.Profile.SitioAsignado is { } site
            ? $"{site.HoraEntrada:HH:mm} – {site.HoraSalida:HH:mm} · Tolerancia: {site.ToleranciaMin} min"
            : "";
        if (!IsEmployee)
        {
            Message = "Tu cuenta es de supervisor. Las marcaciones están disponibles para empleados.";
            return;
        }
        if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
            Message = await sync.RunAsync();

        await RefreshStateAsync();
        await RefreshPositionAsync();
    });

    [RelayCommand]
    private Task LocateAsync() => RunAsync(RefreshPositionAsync);

    private async Task RefreshPositionAsync()
    {
        CanMark = false;
        Distance = "";
        LocationDiagnostic = "";
        if (session.Current?.Profile.SitioAsignado is not { Activo: true } site)
        {
            Message = "Tu cuenta necesita un sitio asignado activo para marcar.";
            return;
        }
        var position = await device.LocateAsync(site, value => LocationDiagnostic = value);
        Distance = $"{(position.Inside ? "Dentro" : "Fuera")} · {position.Distance:N0} m del sitio · Radio: {site.RadioMetros} m";
        CanMark = true;
    }

    private async Task RefreshStateAsync()
    {
        if (session.Current is not { } active || active.Profile.Rol != Rol.Empleado)
            return;
        next = await store.NextTypeAsync(active.Profile.Id, DateTime.UtcNow);
        Action = next == TipoMarcacion.Entrada ? "Marcar entrada" : "Marcar salida";
        if (session.Current?.Login.Token == active.Login.Token)
            await notifications.ScheduleAsync(active.Profile.SitioAsignado, next == TipoMarcacion.Salida);
    }

    [RelayCommand]
    private Task MarkAsync() => RunAsync(async () =>
    {
        if (!CanMark || session.Current?.Profile.SitioAsignado is not { } site)
            return;

        var previous = next;
        await RefreshStateAsync();
        if (previous != next)
        {
            Message = "Cambió el tipo de marcación. Revisa el botón y vuelve a pulsarlo.";
            return;
        }
        await navigation.ConfirmAsync(new Dictionary<string, object> { ["site"] = site, ["type"] = next });
    });

    [RelayCommand]
    private Task HistoryAsync() => RunAsync(navigation.HistoryAsync);

    [RelayCommand]
    private Task PersonasAsync() => RunAsync(() => Shell.Current.GoToAsync("personas"));

    [RelayCommand]
    private Task SignOutAsync() => RunAsync(() => session.EndAsync());

    [RelayCommand]
    private Task SyncAsync() => RunAsync(async () =>
    {
        Message = await sync.RunAsync();
        await RefreshStateAsync();
    });

    public Task RefreshAfterSyncAsync(string result) => RunAsync(async () =>
    {
        Message = result;
        await RefreshStateAsync();
    });

    [RelayCommand]
    private Task MapAsync() => RunAsync(async () =>
    {
        if (session.Current?.Profile.SitioAsignado is { } site)
            await Map.Default.OpenAsync(site.Latitud, site.Longitud, new MapLaunchOptions { Name = site.Nombre });
    });

    [RelayCommand]
    private Task GeofenceAsync() => RunAsync(() => Shell.Current.GoToAsync("geocerca"));

    [RelayCommand]
    private Task EnableRemindersAsync() => RunAsync(async () =>
    {
        await notifications.EnableAsync();
        await RefreshStateAsync();
        Message = "Recordatorios de asistencia habilitados.";
    });
}
