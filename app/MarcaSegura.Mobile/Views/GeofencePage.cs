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
    private readonly VerticalStackLayout content = new() { Spacing = 16, Padding = 20, MaximumWidthRequest = 1000 };
    private bool initialized;
#if ANDROID
    private NativeMap? map;
#endif

    public GeofencePage(SessionState session, IDeviceCapture device)
    {
        this.session = session;
        this.device = device;
        Title = "Mapa y geocerca";
        var header = new BrandHeader { Title = Title };
        refresh.Clicked += async (_, _) => await RefreshAsync();
        var external = new Button { Text = "Abrir sitio en mapas" };
        external.Clicked += OpenExternal;
        content.Add(header);
        content.Add(status);
        content.Add(note);
        content.Add(refresh);
        content.Add(loading);
        content.Add(external);
        Content = new ScrollView { Content = content };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (initialized)
            return;
        initialized = true;
        await RefreshAsync();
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
            status.Text = "Se requiere un sitio asignado activo.";
            return;
        }

        refresh.IsEnabled = false;
        loading.IsRunning = true;
        status.Text = $"Buscando ubicación · Radio de {site.RadioMetros:N0} m";
        try
        {
            RenderSite(site, null);
            var position = await device.LocateAsync(site);
            if (AssignedSite?.Id != site.Id)
                return;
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
#if ANDROID
        if (!AndroidMapAvailable(out var reason))
        {
            note.Text = reason;
            RenderDiagram(site, position);
            return;
        }

        note.Text = Connectivity.Current.NetworkAccess == NetworkAccess.Internet
            ? site.Nombre
            : $"{site.Nombre} · Los mosaicos pueden faltar sin conexión.";
        if (map is null)
        {
            map = new NativeMap { HeightRequest = 380, IsShowingUser = false };
            SemanticProperties.SetDescription(map, "Mapa con sitio asignado, geocerca y posición del empleado");
            content.Insert(1, map);
        }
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
#else
        note.Text = $"{site.Nombre} · Consulta el radio y la precisión aquí o abre el sitio en la aplicación de mapas del equipo.";
        RenderDiagram(site, position);
#endif
    }

    private GraphicsView? diagram;

    private void RenderDiagram(SitioResponse site, Position? position)
    {
        if (diagram is null)
        {
            diagram = new GraphicsView { HeightRequest = 260 };
            SemanticProperties.SetDescription(diagram, "Esquema de la geocerca del sitio y la ubicación relativa del empleado");
            content.Insert(1, diagram);
        }
        diagram.Drawable = new GeofenceDiagram(site, position);
        diagram.Invalidate();
    }

#if ANDROID
    private static bool AndroidMapAvailable(out string reason)
    {
        var context = Android.App.Application.Context;
        var manager = context.PackageManager!;
        try
        {
            var playServices = manager.GetApplicationInfo("com.google.android.gms", Android.Content.PM.PackageInfoFlags.MetaData);
            if (playServices?.Enabled != true)
            {
                reason = "Google Play Services está deshabilitado. Puedes consultar la geocerca y abrir un mapa externo.";
                return false;
            }
            var application = manager.GetApplicationInfo(context.PackageName!, Android.Content.PM.PackageInfoFlags.MetaData);
            var key = application?.MetaData?.GetString("com.google.android.geo.API_KEY");
            if (string.IsNullOrWhiteSpace(key) || key == "UNCONFIGURED")
            {
                reason = "La clave del mapa integrado no está configurada. Puedes abrir el mapa externo.";
                return false;
            }
        }
        catch (Android.Content.PM.PackageManager.NameNotFoundException)
        {
            reason = "Google Play Services no está disponible. Puedes consultar la geocerca y abrir un mapa externo.";
            return false;
        }
        reason = "";
        return true;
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
