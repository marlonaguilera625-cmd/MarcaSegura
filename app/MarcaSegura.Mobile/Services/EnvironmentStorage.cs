using System.Security.Cryptography;
using System.Text;

namespace MarcaSegura.Mobile.Services;

internal static class EnvironmentStorage
{
    internal static string ForCurrentApi(string original) => ForApi(ApiConfiguration.BaseAddress, original);

    internal static string ForApi(Uri endpoint, string original)
    {
        // Preserve files and SecureStorage keys from the original local demo and development app.
        if (endpoint.IsLoopback || endpoint.Host == "10.0.2.2")
            return original;

        var scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint.AbsoluteUri)))[..24];
        return $"{scope}-{original}";
    }
}
