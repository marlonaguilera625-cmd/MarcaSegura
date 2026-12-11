using Asistencia.Application;
using BruTile;
using BruTile.Cache;
using BruTile.Predefined;
using BruTile.Web;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Nts;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling.Fetcher;
using Mapsui.Tiling.Layers;
using MapControl = Mapsui.UI.Maui.MapControl;
using MarcaSegura.Mobile.Services;
using Coordinate = NetTopologySuite.Geometries.Coordinate;
using LinearRing = NetTopologySuite.Geometries.LinearRing;
using Polygon = NetTopologySuite.Geometries.Polygon;
using Brush = Mapsui.Styles.Brush;
using MapColor = Mapsui.Styles.Color;

namespace MarcaSegura.Mobile.Views;

internal sealed class OpenStreetGeofenceMap : MapControl
{
    internal const string AttributionUrl = "https://www.openstreetmap.org/copyright";
    private const string UserAgent = "MarcaSegura-NovaCapital/1.1.0 (+https://github.com/marlonaguilera625-cmd/MarcaSegura)";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly Lazy<FileCache> Cache = new(() => new FileCache(
        Path.Combine(FileSystem.CacheDirectory, "osm-standard-v1"), "png", TimeSpan.FromDays(7)));
    private readonly MemoryLayer overlay = new("Geocerca y posiciones") { Style = null };

    public OpenStreetGeofenceMap(Action reportTileError)
    {
        var source = new HttpTileSource(new GlobalSphericalMercator(),
            "https://tile.openstreetmap.org/{z}/{x}/{y}.png", name: "OpenStreetMap",
            attribution: new Attribution("© OpenStreetMap contributors", AttributionUrl),
            configureHttpRequestMessage: request => request.Headers.UserAgent.ParseAdd(UserAgent),
            persistentCache: Cache.Value);
        var tiles = new TileLayer(source, dataFetchStrategy: new DataFetchStrategy(0), httpClient: Client);
        tiles.DataChanged += (_, args) =>
        {
            if (args.Error is not null)
                reportTileError();
        };
        Map = new Mapsui.Map { CRS = "EPSG:3857" };
        Map.Layers.Add(tiles);
        Map.Layers.Add(overlay);
        SemanticProperties.SetDescription(this, "Mapa interactivo con el sitio, su geocerca y tu ubicación actual");
    }

    internal void ShowSite(SitioResponse site, Position? position)
    {
        var ring = GeofenceGeometry.Ring(site.Longitud, site.Latitud, site.RadioMetros)
            .Select(point => Project(point.Longitude, point.Latitude)).ToArray();
        var color = position?.Inside == false ? new MapColor(169, 73, 4) : new MapColor(11, 85, 160);
        var fence = new GeometryFeature { Geometry = new Polygon(new LinearRing(ring)) };
        fence.Styles.Add(new VectorStyle
        {
            Fill = new Brush(new MapColor(color.R, color.G, color.B, 45)),
            Outline = new Pen(color, 3)
        });

        var features = new List<IFeature>
        {
            fence,
            Marker(Project(site.Longitud, site.Latitud), "Sitio asignado", new MapColor(11, 85, 160))
        };
        if (position is not null)
            features.Add(Marker(Project(position.Location.Longitude, position.Location.Latitude),
                "Ubicación actual", new MapColor(21, 128, 61)));
        overlay.Features = features;
        if (overlay.Extent is { } bounds)
            Map.Navigator.ZoomToBox(bounds.Grow(Math.Max(45, Math.Max(bounds.Width, bounds.Height) * 0.16)));
        overlay.DataHasChanged();
        Refresh();
    }

    private static Coordinate Project(double longitude, double latitude)
    {
        var (x, y) = SphericalMercator.FromLonLat(longitude, Math.Clamp(latitude, -85.05112878, 85.05112878));
        return new Coordinate(x, y);
    }

    private static PointFeature Marker(Coordinate point, string label, MapColor color)
    {
        var feature = new PointFeature(new MPoint(point.X, point.Y));
        feature.Styles.Add(new SymbolStyle
        {
            SymbolScale = 0.85,
            Fill = new Brush(color),
            Outline = new Pen(MapColor.White, 2)
        });
        feature.Styles.Add(new LabelStyle
        {
            Text = label,
            ForeColor = new MapColor(10, 31, 68),
            BackColor = new Brush(MapColor.White),
            Offset = new Offset(0, 22)
        });
        return feature;
    }
}
