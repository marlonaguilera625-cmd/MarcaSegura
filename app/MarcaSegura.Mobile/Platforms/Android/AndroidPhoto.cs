using Android.Graphics;
using AndroidX.ExifInterface.Media;
using Asistencia.Application;

namespace MarcaSegura.Mobile.Services;

internal static class AndroidPhoto
{
    public static byte[] Encode(Stream input)
    {
        using var source = new MemoryStream();
        input.CopyTo(source);
        source.Position = 0;
        using var exif = new ExifInterface(source);
        source.Position = 0;
        using var bounds = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeStream(source, null, bounds);
        source.Position = 0;

        const int maxSide = 1280;
        var sample = 1;
        while (Math.Max(bounds.OutWidth, bounds.OutHeight) / (sample * 2) >= maxSide)
            sample *= 2;

        using var options = new BitmapFactory.Options { InSampleSize = sample };
        using var original = BitmapFactory.DecodeStream(source, null, options)
            ?? throw new InvalidOperationException("No se pudo leer la selfie. Toma otra foto.");
        using var transform = new Matrix();
        var scale = Math.Min(1f, (float)maxSide / Math.Max(original.Width, original.Height));
        transform.SetScale(exif.IsFlipped ? -scale : scale, scale);
        transform.PostRotate(exif.RotationDegrees);
        var image = Bitmap.CreateBitmap(original, 0, 0, original.Width, original.Height, transform, true)
            ?? throw new InvalidOperationException("No se pudo preparar la selfie.");

        try
        {
            using var output = new MemoryStream();
            for (var quality = 75; quality >= 35; quality -= 10)
            {
                output.SetLength(0);
                if (image.Compress(Bitmap.CompressFormat.Jpeg!, quality, output)
                    && output.Length is > 0 and <= MarcacionService.MaximoFotoBytes)
                    return output.ToArray();
            }
        }
        finally
        {
            if (!ReferenceEquals(image, original))
                image.Dispose();
        }

        throw new InvalidOperationException("La selfie supera los 500 KB. Toma otra foto.");
    }
}
