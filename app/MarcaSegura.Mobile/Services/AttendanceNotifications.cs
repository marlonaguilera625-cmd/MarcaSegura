using Asistencia.Application;
using Asistencia.Domain;

namespace MarcaSegura.Mobile.Services;

public sealed partial class AttendanceNotifications
{
    private const string Preference = "asistencia.recordatorios";

    public async Task EnableAsync()
    {
#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(33)
            && await Permissions.RequestAsync<NotificationPermission>() != PermissionStatus.Granted)
            throw new PermissionException("Permite las notificaciones para recibir recordatorios y resultados de sincronización.");
        if (!AndroidNotifications.NotificationsEnabled)
            throw new PermissionException("Activa las notificaciones de Marca Segura desde Ajustes.");
        Preferences.Default.Set(Preference, true);
#else
        await Task.CompletedTask;
        throw new InvalidOperationException("Los recordatorios están disponibles en Android.");
#endif
    }

    public void Schedule(SitioResponse? site, bool openShift)
    {
#if ANDROID
        Cancel();
        if (site is not { Activo: true } || !Enabled)
            return;

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(HoraHonduras.Local(now));
        var start = HoraHonduras.InicioUtc(today).Add(site.HoraEntrada.ToTimeSpan()).AddMinutes(-10);
        AndroidNotifications.Remind(1, start > now ? start : start.AddDays(1), repeat: true);
        var end = HoraHonduras.InicioUtc(today).Add(site.HoraSalida.ToTimeSpan());
        if (openShift && end > now)
            AndroidNotifications.Remind(2, end, repeat: false);
#endif
    }

    public void Cancel()
    {
#if ANDROID
        AndroidNotifications.Cancel(1);
        AndroidNotifications.Cancel(2);
#endif
    }

    public void Report(int sent, int rejected)
    {
#if ANDROID
        if (Enabled)
            AndroidNotifications.Show(3, "Sincronización de asistencia", $"Enviadas: {sent}. Rechazadas: {rejected}.");
#endif
    }

#if ANDROID
    private static bool Enabled => Preferences.Default.Get(Preference, false) && AndroidNotifications.NotificationsEnabled;

    private sealed class NotificationPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            OperatingSystem.IsAndroidVersionAtLeast(33) ? [(Android.Manifest.Permission.PostNotifications, true)] : [];
    }
#endif
}
