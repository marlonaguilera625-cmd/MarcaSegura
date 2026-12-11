using Asistencia.Application;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.Views;

// Local schematic for environments where map tiles are unavailable.
internal sealed class GeofenceDiagram(SitioResponse site, Position? position) : IDrawable
{
    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.FillColor = Color.FromArgb("#E9F2FF");
        canvas.FillRoundedRectangle(dirtyRect, 16);
        var x = dirtyRect.Center.X;
        var y = dirtyRect.Center.Y - 13;
        var available = Math.Max(1, Math.Min(dirtyRect.Width, dirtyRect.Height) / 2 - 40);
        var scale = available / Math.Max(1, Math.Max(site.RadioMetros, position?.Distance ?? 0));
        var radius = (float)(site.RadioMetros * scale);
        canvas.FillColor = Color.FromArgb("#330B55A0");
        canvas.FillCircle(x, y, radius);
        canvas.StrokeColor = Color.FromArgb("#0B55A0");
        canvas.StrokeSize = 2;
        canvas.DrawCircle(x, y, radius);
        canvas.FillColor = Color.FromArgb("#0A1F44");
        canvas.FillCircle(x, y, 6);

        if (position is not null)
        {
            var bearing = Bearing(site, position.Location.Latitude, position.Location.Longitude);
            var displacement = position.Distance * scale;
            canvas.FillColor = position.Inside ? Color.FromArgb("#15803D") : Color.FromArgb("#A34904");
            canvas.FillCircle(x + (float)(Math.Sin(bearing) * displacement), y - (float)(Math.Cos(bearing) * displacement), 5);
        }

        canvas.FontColor = Color.FromArgb("#0A1F44");
        canvas.FontSize = 12;
        canvas.DrawString("Esquema · Sitio y posición relativa", dirtyRect.Center.X, dirtyRect.Bottom - 18, HorizontalAlignment.Center);
    }

    private static double Bearing(SitioResponse site, double latitude, double longitude)
    {
        var radians = Math.PI / 180;
        var from = site.Latitud * radians;
        var to = latitude * radians;
        var longitudeDelta = (longitude - site.Longitud) * radians;
        return Math.Atan2(Math.Sin(longitudeDelta) * Math.Cos(to),
            Math.Cos(from) * Math.Sin(to) - Math.Sin(from) * Math.Cos(to) * Math.Cos(longitudeDelta));
    }
}
