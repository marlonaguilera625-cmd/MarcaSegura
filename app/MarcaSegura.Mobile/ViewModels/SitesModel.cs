using Asistencia.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Net;
using System.Text.Json;

namespace MarcaSegura.Mobile.ViewModels;

public sealed partial class SitesModel(SessionState session, ApiClient api) : SupervisorScreen(session)
{
    [ObservableProperty] private IReadOnlyList<SitioResponse> sites = [];
    [ObservableProperty] private bool empty;
    [ObservableProperty] private bool editing;
    [ObservableProperty] private bool existing;
    [ObservableProperty] private string formTitle = "";
    [ObservableProperty] private string siteName = "";
    [ObservableProperty] private string address = "";
    [ObservableProperty] private string latitude = "";
    [ObservableProperty] private string longitude = "";
    [ObservableProperty] private double radius = 100;
    [ObservableProperty] private TimeSpan start = TimeSpan.FromHours(8);
    [ObservableProperty] private TimeSpan end = TimeSpan.FromHours(17);
    [ObservableProperty] private string tolerance = "0";
    [ObservableProperty] private bool activeSite = true;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConfirmingDelete))]
    public partial SitioResponse? SiteToDelete { get; set; }
    private int? selectedId;
    public bool ConfirmingDelete => SiteToDelete is not null;

    [RelayCommand]
    private Task LoadAsync() => RunAsync(ReloadAsync);

    private async Task ReloadAsync()
    {
        Empty = false;
        try
        {
            Sites = await api.SitesAsync(Active.Login.Token);
        }
        catch (JsonException)
        {
            Message = "La API devolvió los sitios en un formato que la aplicación no pudo leer.";
            return;
        }

        Empty = Sites.Count == 0;
    }

    [RelayCommand]
    private void New() => Open(null);

    [RelayCommand]
    private void Edit(SitioResponse site) => Open(site);

    [RelayCommand]
    private void RequestDelete(SitioResponse site)
    {
        if (!IsBusy)
            SiteToDelete = site;
    }

    [RelayCommand]
    private void CancelDelete()
    {
        if (!IsBusy)
            SiteToDelete = null;
    }

    [RelayCommand]
    private Task ConfirmDeleteAsync()
    {
        if (SiteToDelete is not { } site)
            return Task.CompletedTask;

        return RunAsync(async () =>
        {
            SiteToDelete = null;

            try
            {
                await api.DeleteSiteAsync(Active.Login.Token, site.Id);
            }
            catch (ApiException ex) when (ex.Status == HttpStatusCode.Conflict)
            {
                Message = "El sitio tiene marcaciones o empleados asignados. Puedes desactivarlo desde Editar sitio.";
                return;
            }

            if (selectedId == site.Id)
            {
                selectedId = null;
                Editing = false;
                Existing = false;
            }

            Sites = Sites.Where(item => item.Id != site.Id).ToArray();
            Empty = Sites.Count == 0;
            Message = "Sitio eliminado.";
        });
    }

    [RelayCommand]
    private Task MapAsync(SitioResponse site) => RunAsync(async () =>
        await Map.Default.OpenAsync(site.Latitud, site.Longitud, new MapLaunchOptions { Name = site.Nombre }));

    private void Open(SitioResponse? site)
    {
        if (IsBusy)
            return;
        selectedId = site?.Id;
        Existing = selectedId.HasValue;
        FormTitle = Existing ? "Editar sitio" : "Nuevo sitio";
        SiteName = site?.Nombre ?? "";
        Address = site?.Direccion ?? "";
        Latitude = site?.Latitud.ToString("G", CultureInfo.InvariantCulture) ?? "";
        Longitude = site?.Longitud.ToString("G", CultureInfo.InvariantCulture) ?? "";
        Radius = site?.RadioMetros ?? 100;
        Start = site?.HoraEntrada.ToTimeSpan() ?? TimeSpan.FromHours(8);
        End = site?.HoraSalida.ToTimeSpan() ?? TimeSpan.FromHours(17);
        Tolerance = site?.ToleranciaMin.ToString(CultureInfo.InvariantCulture) ?? "0";
        ActiveSite = site?.Activo ?? true;
        Editing = true;
        Message = "";
    }

    [RelayCommand]
    private void Cancel()
    {
        if (!IsBusy)
            Editing = false;
    }

    [RelayCommand]
    private Task LocateAsync() => RunAsync(async () =>
    {
        if (await Permissions.RequestAsync<Permissions.LocationWhenInUse>() != PermissionStatus.Granted)
            throw new PermissionException("Activa el permiso de ubicación precisa para tomar el centro del sitio.");
        if (!Geolocation.Default.IsEnabled)
            throw new InvalidOperationException("Activa la ubicación del dispositivo y vuelve a intentar.");
        var location = await ReadCenterAsync();
        if (location is null || location.IsFromMockProvider || location.Accuracy is not (>= 0 and <= 100))
            throw new InvalidOperationException("No se obtuvo una ubicación válida con precisión de hasta 100 m. Puedes escribir el centro manualmente.");
        Latitude = location.Latitude.ToString("G", CultureInfo.InvariantCulture);
        Longitude = location.Longitude.ToString("G", CultureInfo.InvariantCulture);
    });

    [RelayCommand]
    private Task SaveAsync() => RunAsync(async () =>
    {
        var token = Active.Login.Token;
        var request = new ActualizarSitioRequest
        {
            Nombre = SiteName.Trim(), Direccion = Address.Trim(), Latitud = Coordinate(Latitude),
            Longitud = Coordinate(Longitude), RadioMetros = (int)Math.Round(Radius),
            HoraEntrada = TimeOnly.FromTimeSpan(Start), HoraSalida = TimeOnly.FromTimeSpan(End),
            ToleranciaMin = int.TryParse(Tolerance, out var minutes) ? minutes : null,
            Activo = ActiveSite
        };

        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, true))
            throw new InvalidOperationException(string.Join("\n", errors.Select(error => error.ErrorMessage)));

        if (selectedId is int id)
            await api.UpdateSiteAsync(token, id, request);
        else
            await api.CreateSiteAsync(token, request);
        Editing = false;
        Message = "Sitio guardado.";
        await ReloadAsync();
    });

    private static double? Coordinate(string text) =>
        double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value) ? value : null;

    private static async Task<Location?> ReadCenterAsync()
    {
#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(31))
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            var reading = await AndroidFreshLocation.ReadAsync(100, deadline.Token);
            return reading is { Fresh: true } ? reading.Point : null;
        }
#endif
        return await Geolocation.Default.GetLocationAsync(
            new GeolocationRequest(GeolocationAccuracy.High, TimeSpan.FromSeconds(20)));
    }
}
