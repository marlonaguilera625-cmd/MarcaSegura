using Asistencia.Domain;
using System.ComponentModel.DataAnnotations;

namespace Asistencia.Application;

public sealed record LoginRequest(
    [Required, StringLength(100)] string NombreUsuario,
    [Required, StringLength(1024)] string Password);

public sealed record LoginResponse(string Token, DateTimeOffset Vencimiento, Rol Rol);
public sealed record PerfilResponse(int Id, string NombreUsuario, string Nombre, Rol Rol, SitioResponse? SitioAsignado);

public record CrearSitioRequest : IValidatableObject
{
    [Required, StringLength(100)] public string Nombre { get; init; } = "";
    [Required, StringLength(250)] public string Direccion { get; init; } = "";
    [Required, Range(-90d, 90d)] public double? Latitud { get; init; }
    [Required, Range(-180d, 180d)] public double? Longitud { get; init; }
    [Required, Range(50, 500)] public int? RadioMetros { get; init; }
    [Required] public TimeOnly? HoraEntrada { get; init; }
    [Required] public TimeOnly? HoraSalida { get; init; }
    [Required, Range(0, 30)] public int? ToleranciaMin { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HoraSalida <= HoraEntrada)
            yield return new ValidationResult("La salida debe ser posterior a la entrada.", [nameof(HoraSalida)]);
    }
}

public sealed record ActualizarSitioRequest : CrearSitioRequest
{
    public bool? Activo { get; init; }
}

public sealed record SitioResponse(int Id, string Nombre, string Direccion, double Latitud, double Longitud,
    int RadioMetros, TimeOnly HoraEntrada, TimeOnly HoraSalida, int ToleranciaMin, bool Activo)
{
    public static SitioResponse De(Sitio sitio) =>
        new(sitio.Id, sitio.Nombre, sitio.Direccion, sitio.Latitud, sitio.Longitud, sitio.RadioMetros,
            sitio.HoraEntrada, sitio.HoraSalida, sitio.ToleranciaMin, sitio.Activo);
}

public sealed record MarcaResumen(Guid Id, int SitioId, TipoMarcacion Tipo, DateTime FechaHoraDispositivo,
    DateTime FechaHoraServidor, double Latitud, double Longitud, double PrecisionMetros, int DistanciaSitioM,
    bool DentroGeocerca, bool LlegadaTarde, string? Observacion);

public sealed record CrearMarcacionRequest
{
    [Required] public Guid? Id { get; init; }
    [Required] public int? SitioId { get; init; }
    [Required] public TipoMarcacion? Tipo { get; init; }
    [Required] public DateTime? FechaHoraDispositivo { get; init; }
    [Required, Range(-90d, 90d)] public double? Latitud { get; init; }
    [Required, Range(-180d, 180d)] public double? Longitud { get; init; }
    [Required, Range(0d, 100d)] public double? PrecisionMetros { get; init; }
    [Required] public string SelfieBase64 { get; init; } = "";
    [StringLength(300)] public string? Observacion { get; init; }
    public bool IsFromMockProvider { get; init; }
}

public sealed record MarcacionDetalle(Guid Id, int EmpleadoId, int SitioId, TipoMarcacion Tipo,
    DateTime FechaHoraDispositivo, DateTime FechaHoraServidor, double Latitud, double Longitud,
    double PrecisionMetros, int DistanciaSitioM, bool DentroGeocerca, bool LlegadaTarde,
    string SelfieBase64, string? Observacion)
{
    public static MarcacionDetalle De(Marcacion marca) =>
        new(marca.Id, marca.EmpleadoId, marca.SitioId, marca.Tipo, marca.FechaHoraDispositivo,
            marca.FechaHoraServidor, marca.Latitud, marca.Longitud, marca.PrecisionMetros,
            marca.DistanciaSitioM, marca.DentroGeocerca, marca.LlegadaTarde, marca.SelfieBase64,
            marca.Observacion);
}

public sealed record HistorialDia(DateOnly Fecha, double HorasTrabajadas, IReadOnlyList<MarcaResumen> Marcaciones);
