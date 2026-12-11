#if MARCASEGURA_WINDOWS_PREVIEW
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace MarcaSegura.Mobile.Services;

internal static class WindowsPreviewTls
{
    private static readonly X509Certificate2 Root = LoadRoot();

    private static X509Certificate2 LoadRoot()
    {
        using var resource = typeof(WindowsPreviewTls).Assembly
            .GetManifestResourceStream("MarcaSegura.WindowsPreview.ca.cer")
            ?? throw new InvalidOperationException("Falta la CA pública de la vista previa.");
        using var bytes = new MemoryStream();
        resource.CopyTo(bytes);
        return X509CertificateLoader.LoadCertificate(bytes.ToArray());
    }

    internal static HttpClientHandler CreateHandler() => new()
    {
        AllowAutoRedirect = false,
        ServerCertificateCustomValidationCallback = (request, certificate, _, errors) =>
        {
            if (request.RequestUri is not { Scheme: "https", Host: "localhost", Port: 7297 } ||
                certificate is null ||
                (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) != SslPolicyErrors.None)
                return false;

            using var chain = new X509Chain();
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(Root);
            // This private local CA has no revocation service.
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.DisableCertificateDownloads = true;
            chain.ChainPolicy.ApplicationPolicy.Add(new("1.3.6.1.5.5.7.3.1"));
            return chain.Build(certificate);
        }
    };
}
#endif
