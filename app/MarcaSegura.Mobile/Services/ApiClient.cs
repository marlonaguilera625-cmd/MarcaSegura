using Asistencia.Application;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MarcaSegura.Mobile.Services;

public static class ApiConfiguration
{
    public static Uri BaseAddress { get; } = LoadBaseAddress();

    private static Uri LoadBaseAddress()
    {
        var configured = typeof(ApiConfiguration).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute =>
                attribute.Key == "MarcaSeguraApiUrl")?.Value;

#if MARCASEGURA_PRODUCTION
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var address) ||
            address.Scheme != Uri.UriSchemeHttps ||
            address.IsLoopback ||
            address.UserInfo.Length > 0 ||
            address.IdnHost.TrimEnd('.').EndsWith(
                ".localhost", StringComparison.OrdinalIgnoreCase) ||
            address.Host is "0.0.0.0" or "10.0.2.2")
        {
            throw new InvalidOperationException(
                "Configura el endpoint HTTPS de producción de MarcaSegura.");
        }
#else
        configured ??=
#if ANDROID
            "http://10.0.2.2:5073/";
#else
            "http://localhost:5073/";
#endif
#endif
        return new Uri(configured!.TrimEnd('/') + "/");
    }
}

public sealed class ApiException(
    HttpStatusCode status,
    string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;

    public string? BusinessCode { get; init; }
}

public sealed class AuthHandler(
    SessionState session) : DelegatingHandler
{
    internal static readonly HttpRequestOptionsKey<string> SessionToken =
        new("MarcaSeguraSessionToken");

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken ct)
    {
        if (request.Options.TryGetValue(SessionToken, out var token))
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);
        }

        var response = await base.SendAsync(request, ct);

        if (response.StatusCode == HttpStatusCode.Unauthorized &&
            token is not null)
        {
            await session.EndAsync(token);
        }

        return response;
    }
}

public sealed partial class ApiClient(HttpClient http)
{
    internal static readonly JsonSerializerOptions Json =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

    public Task<LoginResponse> LoginAsync(LoginRequest data) =>
        SendAsync<LoginResponse>(
            HttpMethod.Post,
            "api/auth/login",
            null,
            data);

    public Task<PerfilResponse> ProfileAsync(string token) =>
        SendAsync<PerfilResponse>(
            HttpMethod.Get,
            "api/auth/me",
            token);

    // CORRECCION ANDROID:
    // Ejecuta la comprobacion de disponibilidad fuera del hilo principal.
    // Consume completamente la respuesta HTTP antes de liberarla.
    // Conserva la seguridad HTTPS y el tiempo de espera original.

    internal Task<bool> IsAvailableAsync()
    {
        return Task.Run(async () =>
        {
            using var timeout = new CancellationTokenSource(
                TimeSpan.FromSeconds(4));

            try
            {
                using var response = await http.GetAsync(
                    "api/auth/me",
                    HttpCompletionOption.ResponseContentRead,
                    timeout.Token).ConfigureAwait(false);

                return response.StatusCode ==
                    HttpStatusCode.Unauthorized;
            }
            catch (Exception ex) when (
                ex is HttpRequestException or
                OperationCanceledException)
            {
                return false;
            }
        });
    }

    public Task<MarcacionDetalle> CreateAsync(
        string token,
        CrearMarcacionRequest data) =>
        SendAsync<MarcacionDetalle>(
            HttpMethod.Post,
            "api/marcaciones",
            token,
            data);

    public Task<MarcacionDetalle> DetailAsync(
        string token,
        Guid id) =>
        SendAsync<MarcacionDetalle>(
            HttpMethod.Get,
            $"api/marcaciones/{id:D}",
            token);

    public Task<HistorialDia[]> HistoryAsync(
        string token,
        DateTime? since) =>
        SendAsync<HistorialDia[]>(
            HttpMethod.Get,
            since is null
                ? "api/marcaciones/mias"
                : $"api/marcaciones/mias?desde={Uri.EscapeDataString(since.Value.ToString("O"))}",
            token);

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string path,
        string? token,
        object? body = null)
    {
        using var response = await SendAsync(
            method,
            path,
            token,
            body);

        return await response.Content.ReadFromJsonAsync<T>(Json)
            ?? throw new JsonException(
                "La API devolvió una respuesta vacía.");
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method,
        string path,
        string? token,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);

        if (token is not null)
        {
            request.Options.Set(
                AuthHandler.SessionToken,
                token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(
                body,
                options: Json);
        }

        var response = await http.SendAsync(request);

        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        using var errorResponse = response;

        string? message = null;
        string? businessCode = null;

        try
        {
            var problem =
                await response.Content.ReadFromJsonAsync<Problem>();

            businessCode = problem?.BusinessCode;

            message = problem?.Errors is { Count: > 0 }
                ? string.Join(
                    " ",
                    problem.Errors.Values.SelectMany(values => values))
                : problem?.Title;
        }
        catch (Exception ex) when (
            ex is JsonException or
            NotSupportedException)
        {
        }

        throw new ApiException(
            response.StatusCode,
            response.StatusCode switch
            {
                HttpStatusCode.Unauthorized =>
                    token is null
                        ? "Usuario o contraseña incorrectos."
                        : "La sesión venció. Inicia sesión de nuevo.",

                HttpStatusCode.Forbidden =>
                    "Tu rol no tiene permiso para realizar esta operación.",

                HttpStatusCode.NotFound =>
                    "El registro solicitado ya no está disponible.",

                HttpStatusCode.RequestEntityTooLarge =>
                    "La selfie supera el límite de 500 KB.",

                HttpStatusCode.BadRequest or
                HttpStatusCode.Conflict =>
                    message ?? "La API rechazó los datos de la operación.",

                _ =>
                    "La API no está disponible en este momento. Inténtalo nuevamente."
            })
        {
            BusinessCode = businessCode
        };
    }

    private sealed record Problem(
        string? Title,
        Dictionary<string, string[]>? Errors,
        [property: JsonPropertyName("codigo")]
        string? BusinessCode);
}

internal static class Feedback
{
    public static Task ToastAsync(string message)
    {
#if ANDROID
        return MainThread.InvokeOnMainThreadAsync(() =>
            CommunityToolkit.Maui.Alerts.Toast.Make(message).Show());
#else
        return Task.CompletedTask;
#endif
    }

    public static string Message(Exception ex) => ex switch
    {
        ApiException or InvalidOperationException =>
            ex.Message,

        HttpRequestException or OperationCanceledException =>
            "No se pudo conectar con la API. Comprueba la conexión y vuelve a intentar.",

        PermissionException =>
            "Concede el permiso necesario desde Ajustes.",

        _ =>
            "No se pudo completar la operación. Inténtalo nuevamente."
    };

    public static bool IsTemporary(Exception ex) =>
        ex is HttpRequestException or
        OperationCanceledException or
        JsonException ||
        ex is ApiException api &&
        ((int)api.Status >= 500 ||
         (int)api.Status is 408 or 429);
}