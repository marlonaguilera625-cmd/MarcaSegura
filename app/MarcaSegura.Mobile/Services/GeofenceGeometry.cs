namespace MarcaSegura.Mobile.Services;

internal static class GeofenceGeometry
{
    internal const double EarthRadiusMeters = 6_371_000;
    private const double Radians = Math.PI / 180;

    internal static (double Longitude, double Latitude)[] Ring(double longitude, double latitude, double radius)
    {
        const int segments = 72;
        var ring = new (double Longitude, double Latitude)[segments + 1];
        var delta = radius / EarthRadiusMeters;
        var phi = latitude * Radians;
        for (int i = 0; i < segments; i++)
        {
            var bearing = i * 2 * Math.PI / segments;
            var destination = Math.Asin(Math.Clamp(
                Math.Sin(phi) * Math.Cos(delta) + Math.Cos(phi) * Math.Sin(delta) * Math.Cos(bearing), -1, 1));
            var longitudeDelta = Math.Atan2(Math.Sin(bearing) * Math.Sin(delta) * Math.Cos(phi),
                Math.Cos(delta) - Math.Sin(phi) * Math.Sin(destination));
            ring[i] = (longitude + longitudeDelta / Radians, destination / Radians);
        }
        ring[^1] = ring[0];
        return ring;
    }
}
