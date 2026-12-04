namespace MarcaSegura.Mobile.Services;

public interface ILoginNavigation
{
    Task HomeAsync();
}

public sealed class Navigation(SessionState session) : ILoginNavigation
{
    public Task LoginAsync() => MainThread.InvokeOnMainThreadAsync(() => Shell.Current.GoToAsync("//login"));
    public Task HomeAsync() => Shell.Current.GoToAsync(session.Current?.Profile.Rol == Asistencia.Domain.Rol.Supervisor
        ? "//supervisor" : "//marcar");
    public Task HistoryAsync() => Shell.Current.GoToAsync("historial");
    public Task ConfirmAsync(Dictionary<string, object> values) =>
        Shell.Current.GoToAsync("confirmar", new ShellNavigationQueryParameters(values));
    public Task BackAsync() => Shell.Current.GoToAsync("..");
}
