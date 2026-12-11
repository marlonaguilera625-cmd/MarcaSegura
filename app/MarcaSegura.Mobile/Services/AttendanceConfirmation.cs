namespace MarcaSegura.Mobile.Services;

public enum AttendanceConfirmationResult
{
    Confirmed,
    Cancelled,
    Rejected,
    Unavailable,
    NotEnrolled,
    Locked,
    Failed
}

public interface IAttendanceConfirmation
{
    bool IsRequired { get; }
    Task<AttendanceConfirmationResult> ConfirmAsync();
}

public sealed class AttendanceConfirmation : IAttendanceConfirmation
{
    public bool IsRequired { get; } =
#if ANDROID
        true;
#else
        false;
#endif

    public Task<AttendanceConfirmationResult> ConfirmAsync()
    {
#if ANDROID
        return MainThread.InvokeOnMainThreadAsync(AndroidAttendanceBiometrics.ConfirmAsync);
#else
        return Task.FromResult(AttendanceConfirmationResult.Unavailable);
#endif
    }
}
