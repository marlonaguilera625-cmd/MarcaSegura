namespace Asistencia.Domain;

public enum TipoMarcacion { Entrada = 1, Salida = 2 }

public sealed class Marcacion
{
    private Marcacion() { }

    public Marcacion(Guid id, Usuario empleado, Sitio sitio, TipoMarcacion tipo,
        DateTime fechaHoraDispositivo, DateTime fechaHoraServidor, double latitud, double longitud,
        double precisionMetros, string selfieBase64, string? observacion)
    {
        if (id == Guid.Empty || empleado.Rol != Rol.Empleado || sitio.Id != empleado.SitioAsignadoId
            || !Enum.IsDefined(tipo))
            throw new ArgumentException("La marca requiere un identificador, un tipo y el sitio asignado al empleado.");
        if (fechaHoraDispositivo.Kind != DateTimeKind.Utc || fechaHoraServidor.Kind != DateTimeKind.Utc
            || fechaHoraServidor - fechaHoraDispositivo > TimeSpan.FromHours(12)
            || fechaHoraDispositivo - fechaHoraServidor > TimeSpan.FromMinutes(5))
            throw new ArgumentException("La hora del dispositivo está fuera de la ventana permitida.");
        if (!Sitio.CoordenadasValidas(latitud, longitud) || !(precisionMetros is >= 0 and <= 100))
            throw new ArgumentException("Las coordenadas o la precisión son inválidas.");
        if (string.IsNullOrWhiteSpace(selfieBase64) || observacion?.Length > 300)
            throw new ArgumentException("La selfie es obligatoria y la observación admite hasta 300 caracteres.");

        var distancia = sitio.DistanciaA(latitud, longitud);
        DentroGeocerca = distancia <= sitio.RadioMetros;
        if (!DentroGeocerca && string.IsNullOrWhiteSpace(observacion))
            throw new ArgumentException("Una marca fuera de la geocerca requiere una observación.");

        Id = id;
        Empleado = empleado;
        EmpleadoId = empleado.Id;
        Sitio = sitio;
        SitioId = sitio.Id;
        Tipo = tipo;
        FechaHoraDispositivo = fechaHoraDispositivo;
        FechaHoraServidor = fechaHoraServidor;
        Latitud = latitud;
        Longitud = longitud;
        PrecisionMetros = precisionMetros;
        DistanciaSitioM = (int)Math.Round(distancia);
        LlegadaTarde = EsLlegadaTarde(tipo, HoraHonduras.Local(fechaHoraDispositivo), sitio);
        SelfieBase64 = selfieBase64;
        Observacion = observacion;
    }

    public Guid Id { get; private set; }
    public int EmpleadoId { get; private set; }
    public Usuario Empleado { get; private set; } = null!;
    public int SitioId { get; private set; }
    public Sitio Sitio { get; private set; } = null!;
    public TipoMarcacion Tipo { get; private set; }
    public DateTime FechaHoraDispositivo { get; private set; }
    public DateTime FechaHoraServidor { get; private set; }
    public double Latitud { get; private set; }
    public double Longitud { get; private set; }
    public double PrecisionMetros { get; private set; }
    public int DistanciaSitioM { get; private set; }
    public bool DentroGeocerca { get; private set; }
    public bool LlegadaTarde { get; private set; }
    public string SelfieBase64 { get; private set; } = null!;
    public string? Observacion { get; private set; }

    public static bool EsLlegadaTarde(TipoMarcacion tipo, DateTime horaLocal, Sitio sitio) =>
        tipo == TipoMarcacion.Entrada
        && horaLocal.TimeOfDay > sitio.HoraEntrada.ToTimeSpan() + TimeSpan.FromMinutes(sitio.ToleranciaMin);

    public static bool PuedeAlternar(TipoMarcacion tipo, TipoMarcacion? ultimaDelDia) => tipo switch
    {
        TipoMarcacion.Entrada => ultimaDelDia is null or TipoMarcacion.Salida,
        TipoMarcacion.Salida => ultimaDelDia == TipoMarcacion.Entrada,
        _ => false
    };
}
