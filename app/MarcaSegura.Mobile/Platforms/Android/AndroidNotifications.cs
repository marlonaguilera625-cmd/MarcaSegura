using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;

namespace MarcaSegura.Mobile.Services;

[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class AttendanceReminderReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        var id = intent?.GetIntExtra("reminder", 0);
        if (id == 1)
            AndroidNotifications.Show(1, "Entrada", "Tu horario de entrada comienza en 10 minutos.");
        if (id == 2)
            AndroidNotifications.Show(2, "Salida", "Es hora de registrar tu salida.");
    }
}

internal static class AndroidNotifications
{
    private const string Channel = "asistencia";
    private static Context Context => Android.App.Application.Context;
    private static AlarmManager Alarms => (AlarmManager)Context.GetSystemService(Context.AlarmService)!;
    public static bool NotificationsEnabled => NotificationManagerCompat.From(Context)?.AreNotificationsEnabled() == true;

    private static PendingIntent IntentFor(int id)
    {
        using var intent = new Intent(Context, typeof(AttendanceReminderReceiver));
        intent.PutExtra("reminder", id);
        return PendingIntent.GetBroadcast(Context, id, intent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
    }

    public static void Remind(int id, DateTime utc, bool repeat)
    {
        using var pending = IntentFor(id);
        var time = new DateTimeOffset(utc).ToUnixTimeMilliseconds();
        if (repeat)
            Alarms.SetInexactRepeating(AlarmType.RtcWakeup, time, AlarmManager.IntervalDay, pending);
        else
            Alarms.SetAndAllowWhileIdle(AlarmType.RtcWakeup, time, pending);
    }

    public static void Cancel(int id)
    {
        using var pending = IntentFor(id);
        Alarms.Cancel(pending);
    }

    public static void Show(int id, string title, string body)
    {
        if (!NotificationsEnabled)
            return;
        var manager = (NotificationManager)Context.GetSystemService(Context.NotificationService)!;
        using var channel = new NotificationChannel(Channel, "Asistencia", NotificationImportance.Default);
        manager.CreateNotificationChannel(channel);
        using var builder = new NotificationCompat.Builder(Context, Channel);
        builder.SetSmallIcon(Android.Resource.Drawable.IcDialogInfo);
        builder.SetContentTitle(title);
        builder.SetContentText(body);
        builder.SetAutoCancel(true);
        using var notification = builder.Build();
        try { NotificationManagerCompat.From(Context)?.Notify(id, notification); }
        catch (Java.Lang.SecurityException) { }
    }
}
