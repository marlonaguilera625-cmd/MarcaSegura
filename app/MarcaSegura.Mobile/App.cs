using MarcaSegura.Mobile.Services;
using MarcaSegura.Mobile.ViewModels;
using Asistencia.Domain;

namespace MarcaSegura.Mobile;

public sealed class App : Application
{
    private readonly AppShell shell;
    private readonly SessionState session;
    private readonly AttendanceSync sync;

    public App(AppShell shell, SessionState session, AttendanceSync sync,
        AttendanceNotifications notifications, Navigation navigation)
    {
        this.shell = shell;
        this.session = session;
        this.sync = sync;
        Resources.MergedDictionaries.Add(new Resources.Styles());
        session.Ended += () =>
        {
            _ = UpdateNotificationsAsync(notifications.CancelAsync);
            _ = navigation.LoginAsync();
        };
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        sync.Completed += (sent, rejected) => _ = UpdateNotificationsAsync(() => notifications.ReportAsync(sent, rejected));
    }

    private Task UpdateNotificationsAsync(Func<Task> update) => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        try { await update(); }
        catch (Exception ex)
        {
            if (shell.CurrentPage?.BindingContext is ScreenModel model)
                model.Message = Feedback.Message(ex);
        }
    });

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(shell);
        window.Resumed += async (_, _) => await ResumeAsync();
        return window;
    }

    private async void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs args)
    {
        if (args.NetworkAccess == NetworkAccess.Internet)
            await MainThread.InvokeOnMainThreadAsync(ResumeAsync);
    }

    private async Task ResumeAsync()
    {
        try
        {
            if (session.Current is not { } active)
                return;
            if (active.Login.Vencimiento <= DateTimeOffset.UtcNow)
            {
                await session.EndAsync(active.Login.Token);
                return;
            }
            if (active.Profile.Rol != Rol.Empleado || Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
                return;

            var result = await sync.RunAsync();
            if (session.Current?.Login.Token != active.Login.Token)
                return;
            if (shell.CurrentPage?.BindingContext is HomeModel home)
                await home.RefreshAfterSyncAsync(result);
            if (shell.CurrentPage?.BindingContext is HistoryModel history)
                await history.RefreshAfterSyncAsync(result);
        }
        catch (Exception ex)
        {
            if (shell.CurrentPage?.BindingContext is ScreenModel model)
                model.Message = Feedback.Message(ex);
        }
    }
}
