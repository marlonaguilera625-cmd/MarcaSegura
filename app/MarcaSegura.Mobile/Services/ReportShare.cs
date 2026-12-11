using Microsoft.Maui.ApplicationModel.DataTransfer;

namespace MarcaSegura.Mobile.Services;

public interface IReportShare
{
    Task ShareAsync(string fileName, byte[] bytes, Func<bool> stillAuthorized);
}

public sealed class ReportShare : IReportShare
{
    public async Task ShareAsync(string fileName, byte[] bytes, Func<bool> stillAuthorized)
    {
        var folder = Path.Combine(FileSystem.CacheDirectory, "sharing-root", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, fileName);
        await File.WriteAllBytesAsync(path, bytes);
        if (!stillAuthorized())
        {
            File.Delete(path);
            return;
        }
        await Share.RequestAsync(new ShareFileRequest("Compartir reporte de asistencia",
            new ShareFile(path, "text/csv")));
    }
}
