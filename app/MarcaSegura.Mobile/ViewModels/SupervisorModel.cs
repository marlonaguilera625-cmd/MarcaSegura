using Asistencia.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.ViewModels;

public abstract class SupervisorScreen(SessionState session) : ScreenModel
{
    protected SessionState SessionState { get; } = session;
    protected Session Active => SessionState.Current is { Profile.Rol: Rol.Supervisor } active ? active
        : throw new InvalidOperationException("Inicia sesión como supervisor para continuar.");
}

public sealed partial class SupervisorModel(SessionState session, ApiClient api) : SupervisorScreen(session)
{
    [ObservableProperty] public partial string SiteSummary { get; private set; } = "";

    public string Greeting => SessionState.Current is { Profile.Rol: Rol.Supervisor } active ? $"Hola, {active.Profile.Nombre}" : "";

    [RelayCommand]
    private Task RefreshIndicatorsAsync() => RunAsync(async () =>
    {
        var active = Active;
        SiteSummary = "";
        var sites = await api.SitesAsync(active.Login.Token);
        if (SessionState.Current?.Login.Token == active.Login.Token)
        {
            var activeCount = sites.Count(site => site.Activo);
            SiteSummary = $"Activos: {activeCount} · Inactivos: {sites.Length - activeCount}";
        }
    });

    [RelayCommand]
    private Task SitesAsync() => RunAsync(() => Shell.Current.GoToAsync("sitios"));

    [RelayCommand]
    private Task TeamAsync() => RunAsync(() => Shell.Current.GoToAsync("equipo"));

    [RelayCommand]
    private Task ReportAsync() => RunAsync(() => Shell.Current.GoToAsync("reporte"));

    [RelayCommand]
    private Task PersonasAsync() => RunAsync(() => Shell.Current.GoToAsync("personas"));

    [RelayCommand]
    private Task SignOutAsync() => RunAsync(() => SessionState.EndAsync());
}
