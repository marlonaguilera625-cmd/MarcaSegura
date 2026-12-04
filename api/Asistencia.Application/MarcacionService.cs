using System.Buffers.Text;
using Asistencia.Domain;

namespace Asistencia.Application;

public sealed class MarcacionService(IUsuarioRepository usuarios, IMarcacionRepository marcaciones, TimeProvider reloj)
{
    public const int MaximoFotoBytes = 500 * 1024;

    public async Task<MarcacionDetalle?> ObtenerAsync(Guid id, int? empleadoId, CancellationToken ct)
    {
        var marca = await marcaciones.BuscarAsync(id, empleadoId, ct);
        return marca is null ? null : MarcacionDetalle.De(marca);
    }

    public async Task<(RegistroMarcacion Estado, MarcacionDetalle? Marca)> CrearAsync(
        int empleadoId, CrearMarcacionRequest request, CancellationToken ct)
    {
        var ahora = reloj.GetUtcNow().UtcDateTime;
        if (request.Id is not { } id || id == Guid.Empty || request.Tipo is not { } tipo
            || request.FechaHoraDispositivo is not { } fecha || request.Latitud is not { } latitud
            || request.Longitud is not { } longitud || request.PrecisionMetros is not { } precision)
            throw new ArgumentException("Completa los datos obligatorios de la marcación.");

        if (await marcaciones.ExisteAsync(id, ct))
            return (RegistroMarcacion.Duplicada, null);

        if (request.IsFromMockProvider)
            throw new ArgumentException("No se permiten ubicaciones simuladas.");

        ValidarFoto(request.SelfieBase64);

        var empleado = await usuarios.BuscarPorIdAsync(empleadoId, ct);
        if (empleado?.SitioAsignado is not { } sitio || sitio.Id != request.SitioId)
            throw new ArgumentException("La marca debe corresponder al sitio asignado al empleado.");

        var marca = new Marcacion(id, empleado, sitio, tipo, fecha, ahora, latitud, longitud,
            precision, request.SelfieBase64, request.Observacion);
        var estado = await marcaciones.CrearAsync(marca, ct);
        return (estado, estado == RegistroMarcacion.Creada ? MarcacionDetalle.De(marca) : null);
    }

    private static void ValidarFoto(string base64)
    {
        if (!Base64.IsValid(base64.AsSpan(), out var longitud) || longitud == 0)
            throw new ArgumentException("La selfie debe estar codificada en Base64.");
        if (longitud > MaximoFotoBytes)
            throw new FotoDemasiadoGrandeException();

        var bytes = Convert.FromBase64String(base64).AsSpan();
        ReadOnlySpan<byte> jpeg = [0xFF, 0xD8, 0xFF];
        ReadOnlySpan<byte> png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (!bytes.StartsWith(jpeg) && !bytes.StartsWith(png))
            throw new ArgumentException("La selfie debe ser JPEG o PNG.");
    }
}

public sealed class FotoDemasiadoGrandeException : Exception;
