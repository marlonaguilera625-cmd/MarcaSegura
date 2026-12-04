using MarcaSegura.Mobile.Models;

namespace MarcaSegura.Mobile.Services;

public sealed class PersonaDeviceCapture
{
    public async Task<byte[]?> TakeAsync()
    {
        if (!MediaPicker.Default.IsCaptureSupported)
            throw new InvalidOperationException("La cámara no está disponible. Puedes elegir una fotografía.");

        await RequirePermissionAsync<Permissions.Camera>(
            "Permite el acceso a la cámara en Ajustes o elige una foto de la galería.");
#if ANDROID
        // MAUI 10 checks StorageWrite when taking photos on Android versions below API 33.
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
            await RequirePermissionAsync<Permissions.StorageWrite>(
                "Permite el acceso al almacenamiento en Ajustes o elige una foto de la galería.");
#endif
        return await ReadPhotoAsync(await MediaPicker.Default.CapturePhotoAsync());
    }

    public async Task<byte[]?> PickAsync()
    {
        // The assignment requires the single-photo API by name.
#pragma warning disable CS0618
        return await ReadPhotoAsync(await MediaPicker.Default.PickPhotoAsync());
#pragma warning restore CS0618
    }

    public async Task<Location> LocateAsync()
    {
        await RequirePermissionAsync<Permissions.LocationWhenInUse>(
            "Permite el acceso a la ubicación precisa en Ajustes y vuelve a intentar.");
        var timeout = TimeSpan.FromSeconds(20);
        using var deadline = new CancellationTokenSource(timeout);
        try
        {
            var point = await Geolocation.Default.GetLocationAsync(
                new GeolocationRequest(GeolocationAccuracy.High, timeout), deadline.Token);
            if (point is null || !PersonaLocal.CoordenadasValidas(point.Latitude, point.Longitude))
                throw new InvalidOperationException("No se obtuvo una ubicación válida. Vuelve a intentar.");
            return point;
        }
        catch (FeatureNotEnabledException)
        {
            throw new InvalidOperationException("Activa la ubicación del dispositivo y vuelve a intentar.");
        }
        catch (FeatureNotSupportedException)
        {
            throw new InvalidOperationException("Este dispositivo no ofrece un servicio de ubicación.");
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            throw new InvalidOperationException("Se agotó la espera para obtener la ubicación. Vuelve a intentar.");
        }
    }

    private static async Task RequirePermissionAsync<TPermission>(string message)
        where TPermission : Permissions.BasePermission, new()
    {
        var status = await Permissions.CheckStatusAsync<TPermission>();
        if (status != PermissionStatus.Granted)
            status = await Permissions.RequestAsync<TPermission>();
        if (status != PermissionStatus.Granted)
            throw new PermissionException(message);
    }

    private static async Task<byte[]?> ReadPhotoAsync(FileResult? file)
    {
        if (file is null)
            return null;

        using var input = await file.OpenReadAsync();
#if ANDROID
        return await Task.Run(() => AndroidPhoto.Encode(input));
#else
        using var output = new MemoryStream();
        await input.CopyToAsync(output);
        if (output.Length == 0)
            throw new InvalidOperationException("La fotografía está vacía. Elige otra imagen.");
        return output.ToArray();
#endif
    }
}
