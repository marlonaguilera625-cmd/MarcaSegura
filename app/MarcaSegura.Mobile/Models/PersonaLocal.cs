using SQLite;

namespace MarcaSegura.Mobile.Models;

public sealed class PersonaLocal
{
    [PrimaryKey, AutoIncrement] public long Id { get; set; }
    [Indexed] public int OwnerId { get; set; }
    public string Nombre { get; set; } = "";
    public string FotoBase64 { get; set; } = "";
    public double Latitud { get; set; }
    public double Longitud { get; set; }
    public DateTime CreadoUtc { get; set; }

    public static bool CoordenadasValidas(double latitud, double longitud) =>
        latitud is >= -90 and <= 90 && longitud is >= -180 and <= 180;
}
