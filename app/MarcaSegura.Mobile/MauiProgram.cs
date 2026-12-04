using MarcaSegura.Mobile.Services;
using MarcaSegura.Mobile.ViewModels;
using MarcaSegura.Mobile.Views;

namespace MarcaSegura.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<App>();
        builder.Services.AddSingleton(SecureStorage.Default);
        builder.Services.AddSingleton(Connectivity.Current);
        builder.Services.AddSingleton<SessionState>();
        builder.Services.AddSingleton<AttendanceStore>();
        builder.Services.AddSingleton<PersonasStore>();
        builder.Services.AddSingleton<PersonaDeviceCapture>();
        builder.Services.AddTransient<PersonasModel>();
        builder.Services.AddTransient<PersonasPage>();
        builder.Services.AddSingleton<AttendanceSync>();
        builder.Services.AddSingleton<AttendanceNotifications>();
        builder.Services.AddSingleton<IDeviceCapture, DeviceCapture>();
        builder.Services.AddSingleton<Navigation>();
        builder.Services.AddSingleton<ILoginNavigation>(sp => sp.GetRequiredService<Navigation>());
        builder.Services.AddSingleton(sp => new HttpClient(new AuthHandler(sp.GetRequiredService<SessionState>())
        {
            InnerHandler = new HttpClientHandler { AllowAutoRedirect = false }
        })
        {
            BaseAddress = ApiConfiguration.BaseAddress,
            Timeout = TimeSpan.FromSeconds(20)
        });
        builder.Services.AddSingleton<ApiClient>();
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddTransient<LoginModel>();
        builder.Services.AddTransient<HomeModel>();
        builder.Services.AddTransient<ConfirmationModel>();
        builder.Services.AddTransient<HistoryModel>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<ConfirmationPage>();
        builder.Services.AddTransient<HistoryPage>();
        builder.Services.AddTransient<SupervisorModel>();
        builder.Services.AddTransient<SitesModel>();
        builder.Services.AddTransient<TeamModel>();
        builder.Services.AddTransient<ReportModel>();
        builder.Services.AddTransient<SupervisorPage>();
        builder.Services.AddTransient<SitesPage>();
        builder.Services.AddTransient<TeamPage>();
        builder.Services.AddTransient<ReportPage>();
        return builder.Build();
    }
}
