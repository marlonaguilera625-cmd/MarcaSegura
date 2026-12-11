using MarcaSegura.Mobile.Services;
using MarcaSegura.Mobile.ViewModels;
using MarcaSegura.Mobile.Views;
using CommunityToolkit.Maui;
using SkiaSharp.Views.Maui.Controls.Hosting;
#if ANDROID
using Plugin.LocalNotification;
using Microsoft.Maui.Controls.Hosting;
#endif

namespace MarcaSegura.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder().UseMauiApp<App>().UseMauiCommunityToolkit().UseSkiaSharp();
#if ANDROID
        builder.UseLocalNotification();
        builder.UseMauiMaps();
#endif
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
        builder.Services.AddSingleton<IAttendanceConfirmation, AttendanceConfirmation>();
        builder.Services.AddSingleton<IReportShare, ReportShare>();
        builder.Services.AddSingleton<Navigation>();
        builder.Services.AddSingleton<ILoginNavigation>(sp => sp.GetRequiredService<Navigation>());
        builder.Services.AddAttendanceApi();
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddTransient<LoginModel>();
        builder.Services.AddTransient<HomeModel>();
        builder.Services.AddTransient<ConfirmationModel>();
        builder.Services.AddTransient<HistoryModel>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<ConfirmationPage>();
        builder.Services.AddTransient<GeofencePage>();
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
