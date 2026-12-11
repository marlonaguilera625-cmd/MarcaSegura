using System.Buffers.Text;
using System.Globalization;
using System.Text.Json;

namespace MarcaSegura.Mobile.Services;

internal static class CachedSessionToken
{
    internal static bool Matches(Session session, DateTimeOffset now)
    {
        var token = session.Login.Token;
        if (string.IsNullOrEmpty(token) || token.Length > 8192 || session.Profile.Id <= 0 ||
            session.Login.Rol != session.Profile.Rol || !Enum.IsDefined(session.Login.Rol))
            return false;

        var parts = token.Split('.');
        if (parts.Length != 3 || parts.Any(string.IsNullOrEmpty))
            return false;

        try
        {
            // HS256 is verified by the API. Offline, the device trusts only an intact session
            // previously saved after a successful authenticated profile request.
            if (Base64Url.DecodeFromChars(parts[2]).Length != 32)
                return false;
            using var header = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
            using var claims = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
            var payload = claims.RootElement;
            var current = now.ToUnixTimeSeconds();
            return header.RootElement.GetProperty("alg").GetString() == "HS256" &&
                payload.GetProperty("sub").GetString() == session.Profile.Id.ToString(CultureInfo.InvariantCulture) &&
                payload.GetProperty("role").GetString() == session.Profile.Rol.ToString() &&
                payload.GetProperty("nbf").GetInt64() <= current &&
                payload.GetProperty("exp").GetInt64() == session.Login.Vencimiento.ToUnixTimeSeconds() &&
                session.Login.Vencimiento > now;
        }
        catch (Exception ex) when (ex is FormatException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return false;
        }
    }
}
