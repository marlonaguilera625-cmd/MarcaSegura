using Asistencia.Application;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;
using System.Net;

namespace MarcaSegura.Mobile.ViewModels;

public sealed partial class LoginModel(
    ApiClient api, SessionState state, ILoginNavigation navigation, IConnectivity connectivity) : ScreenModel
{
    [ObservableProperty] private string user = "";
    [ObservableProperty] private string password = "";
    [ObservableProperty] private bool hidePassword = true;

    internal Task<bool> IsApiAvailableAsync() => api.IsAvailableAsync();

    [RelayCommand]
    private void TogglePassword() => HidePassword = !HidePassword;

    [RelayCommand]
    private Task SignInAsync() => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(User) || string.IsNullOrWhiteSpace(Password))
        {
            Message = "Escribe tu usuario y contraseña.";
            return;
        }

#if !MARCASEGURA_WINDOWS_PREVIEW
        if (connectivity.NetworkAccess != NetworkAccess.Internet)
        {
            Message = "Necesitas Internet para iniciar sesión.";
            return;
        }
#endif

        var login = await api.LoginAsync(new LoginRequest(User.Trim(), Password));
        Password = "";
        var profile = await api.ProfileAsync(login.Token);
        await state.SaveAsync(new Session(login, profile));
        await navigation.HomeAsync();
    });

    [RelayCommand]
    private Task RestoreAsync() => RunAsync(async () =>
    {
        if (state.Current is not null)
            return;

        StoredSession? snapshot;
        try { snapshot = await state.ReadStoredAsync(); }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException or FormatException)
        {
            await state.EndAsync();
            Message = "Inicia sesión para recuperar el acceso.";
            return;
        }

        if (snapshot is null)
            return;

        var saved = snapshot.Value;
        if (saved.Login.Vencimiento <= DateTimeOffset.UtcNow)
        {
            await state.EndAsync(saved.Login.Token);
            Message = "La sesión venció. Inicia sesión de nuevo.";
            return;
        }

        if (!CachedSessionToken.Matches(saved, DateTimeOffset.UtcNow))
        {
            await state.EndAsync(saved.Login.Token);
            Message = "La sesión guardada no es válida. Inicia sesión de nuevo.";
            return;
        }

        PerfilResponse? validatedProfile = null;
        if (connectivity.NetworkAccess == NetworkAccess.Internet)
        {
            try { validatedProfile = await api.ProfileAsync(saved.Login.Token); }
            catch (Exception ex) when (Feedback.IsTemporary(ex)) { }
            catch (ApiException ex) when (ex.Status is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound or HttpStatusCode.Forbidden)
            {
                await state.EndAsync(saved.Login.Token);
                Message = "La API rechazó la sesión. Inicia sesión de nuevo.";
                return;
            }
        }

        if (snapshot.RequiresOnlineValidation && validatedProfile is null)
        {
            Message = "Conéctate una vez para validar la sesión de la versión anterior.";
            return;
        }

        if (!CachedSessionToken.Matches(saved with { Profile = validatedProfile ?? saved.Profile }, DateTimeOffset.UtcNow))
        {
            await state.EndAsync(saved.Login.Token);
            Message = "La sesión guardada dejó de ser válida. Inicia sesión de nuevo.";
            return;
        }

        if (await state.ActivateStoredAsync(snapshot, validatedProfile))
            await navigation.HomeAsync();
    });
}
