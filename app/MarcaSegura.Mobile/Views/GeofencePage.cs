using Asistencia.Application;
using Asistencia.Domain;
using MarcaSegura.Mobile.Services;
#if ANDROID
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;
using NativeMap = Microsoft.Maui.Controls.Maps.Map;
#endif

namespace MarcaSegura.Mobile.Views;

public sealed class GeofencePage : ContentPage
{
    private readonly SessionState session;
    private readonly IDeviceCapture device;
    private readonly Label status = new() { Text = "Obteniendo ubicación…" };
    private readonly Button refresh = new() { Text = "Actualizar GPS" };
    private readonly ActivityIndicator loading = new();
    private readonly Label note = new() { TextColor = Color.FromArgb("#425671") };
    private readonly ContentView mapHost = new();
    private readonly Button attribution = new() { Text = "© OpenStreetMap contributors", IsVisible = false };
    private GraphicsView? diagram;
    private OpenStreetGeofenceMap? openStreetMap;
    private bool forceOpenStreetMap;
    private bool tileError;
    private bool visible;
    private Session? mapOwner;
    private SitioResponse? shownSite;
    private Position? shownPosition;
#if ANDROID
    private NativeMap? map;
#endif

    public GeofencePage(SessionState session, IDeviceCapture device)
    {
        this.session = session;
        this.device = device;
        Title = "Mapa y geocerca";
        refresh.Clicked += async (_, _) => await RefreshAsync();
        var external = new Button { Text = "Abrir sitio en mapas" };
        external.Clicked += OpenExternal;
        attribution.Clicked += OpenAttribution;
        var footer = new VerticalStackLayout { Spacing = 6, Children = { status, note, refresh, loading, external } };
#if ANDROID
        var switchProvider = new Button { Text = "Usar OpenStreetMap", IsVisible = AndroidMapAvailable() };
        switchProvider.Clicked += (_, _) =>
        {
            if (shownSite is null || !ReferenceEquals(session.Current, mapOwner))
                return;
            forceOpenStreetMap = true;
            switchProvider.IsVisible = false;
            RenderSite(shownSite, shownPosition);
        };
        footer.Add(switchProvider);
#endif
        var viewport = new Grid
        {
            RowDefinitions = { new RowDefinition(GridLength.Star), new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Auto) },
            Padding = 14,
            RowSpacing = 10
        };
        viewport.Add(mapHost);
        Grid.SetRow(attribution, 1);
        viewport.Add(attribution);
        var controls = new ScrollView { Content = footer, MaximumHeightRequest = 195 };
        Grid.SetRow(controls, 2);
        viewport.Add(controls);
        Content = viewport;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        visible = true;
        Connectivity.Current.ConnectivityChanged += NetworkChanged;
        if (shownSite is null || !ReferenceEquals(session.Current, mapOwner))
            await RefreshAsync();
        else
            UpdateProviderNote();
    }

    protected override void OnDisappearing()
    {
        visible = false;
        Connectivity.Current.ConnectivityChanged -= NetworkChanged;
        base.OnDisappearing();
    }

    private SitioResponse? AssignedSite =>
        session.Current is { Profile.Rol: Rol.Empleado, Profile.SitioAsignado: { Activo: true } site }
            ? site : null;

    private async Task RefreshAsync()
    {
        if (loading.IsRunning)
            return;
        if (AssignedSite is not { } site)
        {
            mapHost.Content = null;
            status.Text = "Se requiere un sitio asignado activo.";
            return;
        }

        mapOwner = session.Current;
        refresh.IsEnabled = false;
        loading.IsRunning = true;
        status.Text = $"Buscando ubicación · Radio de {site.RadioMetros:N0} m";
        try
        {
            RenderSite(site, null);
            var position = await device.LocateAsync(site);
            if (!ReferenceEquals(session.Current, mapOwner) || AssignedSite?.Id != site.Id)
            {
                mapHost.Content = null;
                return;
            }
            status.Text = $"{(position.Inside ? "Dentro de zona" : "Fuera de zona")} · {position.Distance:N0} m del sitio · Precisión {position.Accuracy:N0} m · Radio {site.RadioMetros:N0} m";
            RenderSite(site, position);
        }
        catch (Exception ex)
        {
            status.Text = Feedback.Message(ex);
        }
        finally
        {
            loading.IsRunning = false;
            refresh.IsEnabled = true;
        }
    }

    private void RenderSite(SitioResponse site, Position? position)
    {
        shownSite = site;
        shownPosition = position;
        try
        {
            RenderMap(site, position);
        }
        catch (Exception)
        {
            RenderDiagram(site, position, "Mapa no disponible. Se muestra un esquema de la geocerca.");
        }
    }

    private void RenderMap(SitioResponse site, Position? position)
    {
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            RenderDiagram(site, position, "Sin Internet. El GPS y la geocerca se muestran en el esquema local.");
            return;
        }
#if ANDROID
        if (!forceOpenStreetMap && AndroidMapAvailable())
        {
            RenderNativeMap(site, position);
            UpdateProviderNote();
            return;
        }
#endif
        attribution.IsVisible = true;
        if (openStreetMap is null)
        {
            openStreetMap = new OpenStreetGeofenceMap(() => Dispatcher.Dispatch(() =>
            {
                tileError = true;
                if (visible)
                    UpdateProviderNote();
            }));
            openStreetMap.SizeChanged += (_, _) =>
            {
                if (openStreetMap.Width > 0 && openStreetMap.Height > 0 && shownSite is { } loaded &&
                    ReferenceEquals(openStreetMap, mapHost.Content) && ReferenceEquals(session.Current, mapOwner))
                    RenderSite(loaded, shownPosition);
            };
        }
        mapHost.Content = openStreetMap;
        openStreetMap.ShowSite(site, position);
        UpdateProviderNote();
    }

    private void RenderDiagram(SitioResponse site, Position? position, string message)
    {
        diagram ??= new GraphicsView();
        diagram.Drawable = new GeofenceDiagram(site, position);
        mapHost.Content = diagram;
        diagram.Invalidate();
        attribution.IsVisible = false;
        note.Text = message;
    }

    private void NetworkChanged(object? sender, ConnectivityChangedEventArgs args) => Dispatcher.Dispatch(() =>
    {
        if (visible && shownSite is { } site && ReferenceEquals(session.Current, mapOwner))
        {
            tileError = false;
            RenderSite(site, shownPosition);
        }
    });

    private void UpdateProviderNote()
    {
        if (ReferenceEquals(mapHost.Content, diagram) && diagram is not null)
            return;
        var provider = attribution.IsVisible ? "OpenStreetMap · Azul: sitio · Verde: empleado" : "Google Maps";
        note.Text = tileError && attribution.IsVisible
                ? $"{provider}. Algunos mosaicos no se pudieron cargar."
                : provider;
    }

    private async void OpenAttribution(object? sender, EventArgs args)
    {
        try { await Launcher.Default.OpenAsync(new Uri(OpenStreetGeofenceMap.AttributionUrl)); }
        catch (Exception) { status.Text = "No se pudo abrir la licencia de OpenStreetMap."; }
    }

#if ANDROID
    private void RenderNativeMap(SitioResponse site, Position? position)
    {
        if (map is null)
        {
            map = new NativeMap { IsShowingUser = false, IsScrollEnabled = true, IsZoomEnabled = true };
            SemanticProperties.SetDescription(map, "Mapa con sitio asignado, geocerca y posición del empleado");
        }
        mapHost.Content = map;
        attribution.IsVisible = false;
        var center = new Location(site.Latitud, site.Longitud);
        map.Pins.Clear();
        map.MapElements.Clear();
        map.Pins.Add(new Pin { Label = site.Nombre, Location = center, Type = PinType.Place });
        map.MapElements.Add(new Circle
        {
            Center = center,
            Radius = Distance.FromMeters(site.RadioMetros),
            StrokeWidth = 3,
            StrokeColor = position?.Inside == false ? Colors.DarkOrange : Color.FromArgb("#0B55A0"),
            FillColor = position?.Inside == false ? Color.FromArgb("#33D97706") : Color.FromArgb("#330B55A0")
        });
        if (position is not null)
            map.Pins.Add(new Pin { Label = "Ubicación actual", Location = position.Location, Type = PinType.Generic });
        var radius = Math.Clamp(Math.Max(site.RadioMetros, position?.Distance ?? 0) * 1.3, 100, 19_000_000);
        map.MoveToRegion(MapSpan.FromCenterAndRadius(center, Distance.FromMeters(radius)));
    }

    private static bool AndroidMapAvailable()
    {
        var context = Android.App.Application.Context;
        var manager = context.PackageManager!;
        try
        {
            if (Android.Gms.Common.GoogleApiAvailability.Instance?.IsGooglePlayServicesAvailable(context) != 0)
                return false;
            var application = manager.GetApplicationInfo(context.PackageName!, Android.Content.PM.PackageInfoFlags.MetaData);
            var key = application?.MetaData?.GetString("com.google.android.geo.API_KEY");
            return !string.IsNullOrWhiteSpace(key) && key != "UNCONFIGURED";
        }
        catch (Android.Content.PM.PackageManager.NameNotFoundException)
        {
            return false;
        }
    }
#endif

    private async void OpenExternal(object? sender, EventArgs args)
    {
        if (AssignedSite is not { } site)
            return;
        try
        {
            await Microsoft.Maui.ApplicationModel.Map.Default.OpenAsync(site.Latitud, site.Longitud,
                new MapLaunchOptions { Name = site.Nombre });
        }
        catch (Exception ex)
        {
            status.Text = Feedback.Message(ex);
        }
    }
}
