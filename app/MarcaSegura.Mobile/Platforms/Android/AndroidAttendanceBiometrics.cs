using AndroidX.Biometric;
using AndroidX.Core.Content;
using AndroidX.Fragment.App;

namespace MarcaSegura.Mobile.Services;

internal static class AndroidAttendanceBiometrics
{
    private const int Strong = 0x000F; // AndroidX BIOMETRIC_STRONG, without PIN fallback.

    internal static async Task<AttendanceConfirmationResult> ConfirmAsync()
    {
        if (Platform.CurrentActivity is not FragmentActivity activity || activity.IsFinishing || activity.IsDestroyed)
            return AttendanceConfirmationResult.Unavailable;

        var capability = BiometricManager.From(activity).CanAuthenticate(Strong);
        if (capability != 0)
            return capability == 11 ? AttendanceConfirmationResult.NotEnrolled : AttendanceConfirmationResult.Unavailable;

        var executor = ContextCompat.GetMainExecutor(activity);
        if (executor is null)
            return AttendanceConfirmationResult.Unavailable;
        using var callback = new AttendanceCallback();
        using var prompt = new BiometricPrompt(activity, executor, callback);
        using var options = new BiometricPrompt.PromptInfo.Builder()
            .SetTitle("Confirmar marcación")
            .SetSubtitle("Verifica tu identidad con la huella del teléfono")
            .SetAllowedAuthenticators(Strong)
            .SetNegativeButtonText("Cancelar")
            .Build();
        prompt.Authenticate(options);
        try
        {
            return await callback.Completion.Task.WaitAsync(TimeSpan.FromSeconds(45));
        }
        catch (TimeoutException)
        {
            prompt.CancelAuthentication();
            return AttendanceConfirmationResult.Cancelled;
        }
    }

    private sealed class AttendanceCallback : BiometricPrompt.AuthenticationCallback
    {
        internal TaskCompletionSource<AttendanceConfirmationResult> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void OnAuthenticationSucceeded(BiometricPrompt.AuthenticationResult result) =>
            Completion.TrySetResult(AttendanceConfirmationResult.Confirmed);

        public override void OnAuthenticationFailed()
        {
            // The native prompt keeps showing feedback and permits another attempt.
            Rejected = true;
        }

        private bool Rejected { get; set; }

        public override void OnAuthenticationError(int errorCode, Java.Lang.ICharSequence errString) =>
            Completion.TrySetResult(errorCode switch
            {
                1 or 12 => AttendanceConfirmationResult.Unavailable,
                5 or 10 or 13 => Rejected ? AttendanceConfirmationResult.Rejected : AttendanceConfirmationResult.Cancelled,
                7 or 9 => AttendanceConfirmationResult.Locked,
                11 => AttendanceConfirmationResult.NotEnrolled,
                _ => AttendanceConfirmationResult.Failed
            });
    }
}
