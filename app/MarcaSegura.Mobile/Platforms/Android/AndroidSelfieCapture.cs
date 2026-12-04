using Android.App;
using Android.Content;
using Android.Provider;
using Android.Runtime;
using AndroidX.Activity;
using AndroidX.Activity.Result;
using AndroidX.Activity.Result.Contract;
using FileProvider = AndroidX.Core.Content.FileProvider;

namespace MarcaSegura.Mobile.Services;

[Register("com.marcasegura.mobile.SelfieFileProvider")]
public sealed class SelfieFileProvider : FileProvider;

internal static class AndroidSelfieCapture
{
    public static async Task<byte[]?> CaptureAsync()
    {
        var activity = Platform.CurrentActivity as ComponentActivity
            ?? throw new InvalidOperationException("No se pudo abrir la cámara desde la pantalla actual.");

        var directory = Path.Combine(FileSystem.CacheDirectory, "selfies");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"{Guid.NewGuid():N}.jpg");
        using var file = new Java.IO.File(path);
        using var output = FileProvider.GetUriForFile(activity, $"{activity.PackageName}.selfies", file)
            ?? throw new InvalidOperationException("No se pudo preparar el archivo de la selfie.");
        const ActivityFlags grants = ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission;
        using var intent = new Intent(MediaStore.ActionImageCapture);
        intent.PutExtra(MediaStore.ExtraOutput, output);
        using var clip = ClipData.NewRawUri("Selfie", output);
        intent.ClipData = clip;
        intent.AddFlags(grants);
        using var contract = new ActivityResultContracts.StartActivityForResult();
        using var callback = new CaptureResult();
        using var launcher = activity.ActivityResultRegistry.Register($"selfie-{Guid.NewGuid():N}", contract, callback);

        try
        {
            launcher.Launch(intent);
            if (!await callback.Completed.Task)
                return null;

            if (!File.Exists(path) || new FileInfo(path).Length == 0)
                throw new InvalidOperationException("La cámara no entregó la selfie. Toma otra foto.");
            await using var input = File.OpenRead(path);
            return await Task.Run(() => AndroidPhoto.Encode(input));
        }
        catch (ActivityNotFoundException ex)
        {
            throw new InvalidOperationException("No se encontró una aplicación de cámara para tomar la selfie.", ex);
        }
        finally
        {
            launcher.Unregister();
            activity.RevokeUriPermission(output, grants);
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private sealed class CaptureResult : Java.Lang.Object, IActivityResultCallback
    {
        public TaskCompletionSource<bool> Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnActivityResult(Java.Lang.Object? result) =>
            Completed.TrySetResult(result is ActivityResult { ResultCode: (int)Result.Ok });
    }
}
