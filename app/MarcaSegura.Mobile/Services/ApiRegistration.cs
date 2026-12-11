using Microsoft.Extensions.DependencyInjection;

namespace MarcaSegura.Mobile.Services;

internal static class ApiRegistration
{
    internal static IHttpClientBuilder AddAttendanceApi(this IServiceCollection services)
    {
        services.AddTransient<AuthHandler>();
        return services.AddHttpClient<ApiClient>(client =>
            {
                client.BaseAddress = ApiConfiguration.BaseAddress;
                client.Timeout = TimeSpan.FromSeconds(20);
            })
            .ConfigurePrimaryHttpMessageHandler(() =>
#if ANDROID
                new Xamarin.Android.Net.AndroidMessageHandler { AllowAutoRedirect = false })
#elif MARCASEGURA_WINDOWS_PREVIEW
                WindowsPreviewTls.CreateHandler())
#else
                new HttpClientHandler { AllowAutoRedirect = false })
#endif
            .AddHttpMessageHandler<AuthHandler>();
    }
}
