using Asistencia.Application;

namespace MarcaSegura.Mobile.Services;

public sealed record Position(Location Location, double Accuracy, double Distance, bool Inside);

public interface IDeviceCapture
{
    Task<Position> LocateAsync(SitioResponse site, Action<string>? diagnostic = null);
    Task<byte[]?> CaptureAsync();
}

public sealed class DeviceCapture : IDeviceCapture
{
    public async Task<Position> LocateAsync(SitioResponse site, Action<string>? diagnostic = null)
    {
        const double maxAccuracy = 100;
        var timeout = TimeSpan.FromSeconds(
#if ANDROID
            45
#else
            20
#endif
        );
        var permission = PermissionStatus.Unknown;
        Location? point = null;
        TimeSpan? duration = null;
        TimeSpan? age = null;
        string? provider = null;
        var fresh = true;

        try
        {
            permission = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            if (permission == PermissionStatus.Restricted)
                throw new PermissionException("Solo se concedió ubicación aproximada. Abre Ajustes y activa la ubicación precisa para marcar.");
            if (permission != PermissionStatus.Granted)
                throw new PermissionException("Concede el permiso de ubicación mientras usas la app para calcular la distancia al sitio.");

            var timer = System.Diagnostics.Stopwatch.StartNew();
            using var deadline = new CancellationTokenSource(timeout);
            try
            {
#if ANDROID
                if (OperatingSystem.IsAndroidVersionAtLeast(31))
                {
                    var reading = await AndroidFreshLocation.ReadAsync(maxAccuracy, deadline.Token);
                    if (reading is not null)
                    {
                        point = reading.Point;
                        provider = reading.Provider;
                        age = reading.Age;
                        fresh = reading.Fresh;
                    }
                }
                else
#endif
                {
                    point = await Geolocation.Default.GetLocationAsync(
                        new GeolocationRequest(GeolocationAccuracy.High, timeout), deadline.Token);
                    if (point is not null)
                        age = DateTimeOffset.UtcNow - point.Timestamp;
                }
            }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested)
            {
                throw new InvalidOperationException($"Se agotó la espera de {timeout.TotalSeconds:N0} s para obtener la ubicación. Sal a un lugar abierto y vuelve a intentar.");
            }
            finally
            {
                duration = timer.Elapsed;
            }

            if (point is null)
                throw new InvalidOperationException(deadline.IsCancellationRequested || duration >= timeout
                    ? $"Se agotó la espera de {timeout.TotalSeconds:N0} s sin una lectura de ubicación. Sal a un lugar abierto y vuelve a intentar."
                    : "El teléfono no devolvió una lectura de ubicación. Vuelve a intentar.");
            if (point.IsFromMockProvider)
                throw new InvalidOperationException("Se detectó una ubicación simulada. Desactívala y actualiza el GPS.");
            if (!fresh)
                throw new InvalidOperationException("Solo se recibió una lectura anterior a la solicitud. Actualiza la ubicación en un lugar abierto.");
            if (point.Latitude is not (>= -90 and <= 90) || point.Longitude is not (>= -180 and <= 180))
                throw new InvalidOperationException("El teléfono devolvió coordenadas inválidas. Actualiza la ubicación.");
            if (point.Accuracy is not double accuracy || !double.IsFinite(accuracy) || accuracy < 0)
                throw new InvalidOperationException("El teléfono no informó una precisión válida. Actualiza la ubicación.");
            if (accuracy > maxAccuracy)
                throw new InvalidOperationException($"La ubicación tiene una precisión de {accuracy:0.##} m. Se requiere un máximo de 100 m. Sal a un lugar abierto y vuelve a intentar.");

            ReportLocation(diagnostic, permission, point, duration, provider, age, "Lectura válida.");
        }
        catch (FeatureNotEnabledException ex)
        {
            ReportLocation(diagnostic, permission, point, duration, provider, age, $"{ex.GetType().Name}: servicios de ubicación desactivados.");
            throw new InvalidOperationException("Activa la ubicación del teléfono y vuelve a intentar.", ex);
        }
        catch (FeatureNotSupportedException ex)
        {
            ReportLocation(diagnostic, permission, point, duration, provider, age, $"{ex.GetType().Name}: servicio de ubicación no disponible.");
            throw new InvalidOperationException("El teléfono no tiene un servicio de ubicación disponible.", ex);
        }
        catch (Exception ex)
        {
            // Keep platform exception text out of the UI because it may contain location data.
            ReportLocation(diagnostic, permission, point, duration, provider, age,
                ex is InvalidOperationException or PermissionException ? ex.Message : ex.GetType().Name);
            throw;
        }

        // Same Haversine calculation and earth radius as the API.
        const double radians = Math.PI / 180;
        var a = Math.Pow(Math.Sin((point.Latitude - site.Latitud) * radians / 2), 2)
            + Math.Cos(point.Latitude * radians) * Math.Cos(site.Latitud * radians)
            * Math.Pow(Math.Sin((point.Longitude - site.Longitud) * radians / 2), 2);
        var distance = 2 * 6_371_000 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
        return new Position(point, point.Accuracy!.Value, distance, distance <= site.RadioMetros);
    }

    [System.Diagnostics.Conditional("DEBUG")]
    private static void ReportLocation(Action<string>? diagnostic, PermissionStatus permission, Location? point,
        TimeSpan? duration, string? provider, TimeSpan? age, string result)
    {
#if DEBUG
        if (diagnostic is null)
            return;

        var access = permission switch
        {
            PermissionStatus.Granted => "Preciso en Android",
            PermissionStatus.Restricted => "Solo aproximado",
            PermissionStatus.Denied or PermissionStatus.Disabled => "Denegado",
            _ => permission.ToString()
        };
        var accuracy = point?.Accuracy is double value && double.IsFinite(value) && value >= 0
            ? $"{value:0.##} m"
            : "No disponible";
        var elapsed = duration is { } time ? $"{time.TotalSeconds:0.0} s" : "Sin lectura";
        var readingAge = age is { } validAge && validAge >= TimeSpan.Zero ? $"{validAge.TotalSeconds:0.0} s" : "No disponible";
        diagnostic($"GPS Debug\nPermiso: {access}\nPrecisión: {accuracy}\nAntigüedad: {readingAge}\nOrigen: {provider ?? "No disponible"}\nEspera: {elapsed}\nResultado: {result}");
#endif
    }

    public async Task<byte[]?> CaptureAsync()
    {
#if ANDROID
        if (!MediaPicker.Default.IsCaptureSupported)
            throw new InvalidOperationException("La cámara no está disponible en este dispositivo.");
        if (await Permissions.RequestAsync<Permissions.Camera>() != PermissionStatus.Granted)
            throw new PermissionException("El permiso de cámara es necesario para tomar la selfie.");
        var photo = await MediaPicker.Default.CapturePhotoAsync();
        if (photo is null)
            return null;

        await using var input = await photo.OpenReadAsync();
        return await Task.Run(() => AndroidPhoto.Encode(input));
#else
        await Task.CompletedTask;
        throw new InvalidOperationException("La captura de selfies está disponible en Android.");
#endif
    }
}
