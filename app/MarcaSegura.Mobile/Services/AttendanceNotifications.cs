using Asistencia.Application;
using Asistencia.Domain;
#if ANDROID
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
#endif

namespace MarcaSegura.Mobile.Services;

public sealed class AttendanceNotifications
{
    private static readonly string Preference = EnvironmentStorage.ForCurrentApi("asistencia.recordatorios");
#if ANDROID
    private readonly SemaphoreSlim reminders = new(1);
    private const int EntryReminder = 1;
    private const int ExitReminder = 2;
    private const int SyncResult = 3;
#endif

    public async Task EnableAsync()
    {
#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(33)
            && await Permissions.RequestAsync<NotificationPermission>() != PermissionStatus.Granted)
            throw new PermissionException("Permite las notificaciones para recibir recordatorios y resultados de sincronización.");
        if (!await LocalNotificationCenter.Current.AreNotificationsEnabled())
            throw new PermissionException("Activa las notificaciones de Marca Segura desde Ajustes.");
        Preferences.Default.Set(Preference, true);
#else
        await Task.CompletedTask;
        throw new InvalidOperationException("Los recordatorios están disponibles en Android.");
#endif
    }

    public async Task ScheduleAsync(SitioResponse? site, bool openShift)
    {
#if ANDROID
        await reminders.WaitAsync();
        try
        {
            var center = LocalNotificationCenter.Current;
            center.Cancel(EntryReminder, ExitReminder);
            if (site is not { Activo: true } || !await EnabledAsync())
                return;

            var now = DateTime.UtcNow;
            var today = DateOnly.FromDateTime(HoraHonduras.Local(now));
            var start = HoraHonduras.InicioUtc(today).Add(site.HoraEntrada.ToTimeSpan()).AddMinutes(-10);
            var scheduled = await center.Show(new NotificationRequest
            {
                NotificationId = EntryReminder,
                Title = "Entrada",
                Description = "Tu horario de entrada comienza en 10 minutos.",
                Schedule = { NotifyTime = start > now ? start : start.AddDays(1), RepeatType = NotificationRepeat.Daily }
            });
            var end = HoraHonduras.InicioUtc(today).Add(site.HoraSalida.ToTimeSpan());
            if (openShift && end > now)
                scheduled &= await center.Show(new NotificationRequest
                {
                    NotificationId = ExitReminder,
                    Title = "Salida",
                    Description = "Es hora de registrar tu salida.",
                    Schedule = { NotifyTime = end }
                });
            if (!scheduled)
                throw new InvalidOperationException("Android no pudo programar todos los recordatorios.");
        }
        finally { reminders.Release(); }
#else
        await Task.CompletedTask;
#endif
    }

    public Task CancelAsync() => ScheduleAsync(null, false);

    public async Task ReportAsync(int sent, int rejected)
    {
#if ANDROID
        if (await EnabledAsync())
            await LocalNotificationCenter.Current.Show(new NotificationRequest
            {
                NotificationId = SyncResult,
                Title = "Sincronización de asistencia",
                Description = $"Enviadas: {sent}. Rechazadas: {rejected}."
            });
#else
        await Task.CompletedTask;
#endif
    }

#if ANDROID
    private static async Task<bool> EnabledAsync() =>
        Preferences.Default.Get(Preference, false) && await LocalNotificationCenter.Current.AreNotificationsEnabled();

    private sealed class NotificationPermission : Permissions.BasePlatformPermission
    {
        public override (string androidPermission, bool isRuntime)[] RequiredPermissions =>
            OperatingSystem.IsAndroidVersionAtLeast(33) ? [(Android.Manifest.Permission.PostNotifications, true)] : [];
    }
#endif
}
