namespace Asistencia.Domain;

public sealed class Sitio
{
    private Sitio() { }

    public Sitio(string nombre, string direccion, double latitud, double longitud, int radioMetros,
        TimeOnly horaEntrada, TimeOnly horaSalida, int toleranciaMin)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Trim().Length > 100
            || string.IsNullOrWhiteSpace(direccion) || direccion.Trim().Length > 250)
            throw new ArgumentException("El nombre y la dirección son obligatorios y deben respetar su longitud máxima.");
        if (!CoordenadasValidas(latitud, longitud) || radioMetros is < 50 or > 500)
            throw new ArgumentException("El centro o el radio de la geocerca es inválido.");
        if (horaSalida <= horaEntrada || toleranciaMin is < 0 or > 30)
            throw new ArgumentException("La salida debe ser posterior a la entrada y la tolerancia debe estar entre 0 y 30 minutos.");

        Nombre = nombre.Trim();
        Direccion = direccion.Trim();
        Latitud = latitud;
        Longitud = longitud;
        RadioMetros = radioMetros;
        HoraEntrada = horaEntrada;
        HoraSalida = horaSalida;
        ToleranciaMin = toleranciaMin;
        Activo = true;
    }

    public int Id { get; private set; }
    public string Nombre { get; private set; } = null!;
    public string Direccion { get; private set; } = null!;
    public double Latitud { get; private set; }
    public double Longitud { get; private set; }
    public int RadioMetros { get; private set; }
    public TimeOnly HoraEntrada { get; private set; }
    public TimeOnly HoraSalida { get; private set; }
    public int ToleranciaMin { get; private set; }
    public bool Activo { get; private set; }

    public void Desactivar() => Activo = false;

    public void Actualizar(Sitio configuracion, bool? activo)
    {
        Nombre = configuracion.Nombre;
        Direccion = configuracion.Direccion;
        Latitud = configuracion.Latitud;
        Longitud = configuracion.Longitud;
        RadioMetros = configuracion.RadioMetros;
        HoraEntrada = configuracion.HoraEntrada;
        HoraSalida = configuracion.HoraSalida;
        ToleranciaMin = configuracion.ToleranciaMin;
        Activo = activo ?? Activo;
    }

    internal static bool CoordenadasValidas(double latitud, double longitud) =>
        latitud is >= -90 and <= 90 && longitud is >= -180 and <= 180;

    internal double DistanciaA(double latitud, double longitud)
    {
        const double radianesPorGrado = Math.PI / 180;
        const double radioTierraMetros = 6_371_000;
        var senoLatitud = Math.Sin((latitud - Latitud) * radianesPorGrado / 2);
        var senoLongitud = Math.Sin((longitud - Longitud) * radianesPorGrado / 2);
        var a = senoLatitud * senoLatitud + Math.Cos(Latitud * radianesPorGrado)
            * Math.Cos(latitud * radianesPorGrado) * senoLongitud * senoLongitud;
        return 2 * radioTierraMetros * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }
}
