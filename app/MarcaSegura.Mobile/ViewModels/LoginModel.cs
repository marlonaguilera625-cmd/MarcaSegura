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

        if (connectivity.NetworkAccess != NetworkAccess.Internet)
        {
            Message = "Necesitas Internet para iniciar sesión.";
            return;
        }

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

        Session? saved;
        try { saved = await state.ReadAsync(); }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or System.Security.Cryptography.CryptographicException)
        {
            await state.EndAsync();
            Message = "Inicia sesión para recuperar el acceso.";
            return;
        }

        if (saved is null)
            return;

        if (saved.Login.Vencimiento <= DateTimeOffset.UtcNow)
        {
            await state.EndAsync();
            Message = "La sesión venció. Inicia sesión de nuevo.";
            return;
        }

        if (connectivity.NetworkAccess == NetworkAccess.Internet)
        {
            try { saved = saved with { Profile = await api.ProfileAsync(saved.Login.Token) }; }
            catch (Exception ex) when (Feedback.IsTemporary(ex)) { }
            catch (ApiException ex) when (ex.Status == HttpStatusCode.NotFound)
            {
                await state.EndAsync();
                throw;
            }
        }

        await state.SaveAsync(saved);
        await navigation.HomeAsync();
    });
}
