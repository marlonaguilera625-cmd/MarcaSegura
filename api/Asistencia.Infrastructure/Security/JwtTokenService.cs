using System.Security.Claims;
using Asistencia.Application;
using Asistencia.Domain;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Asistencia.Infrastructure.Security;

public sealed record JwtSettings(string Issuer, string Audience, SymmetricSecurityKey SigningKey);

internal sealed class JwtTokenService(JwtSettings settings, TimeProvider clock) : IJwtTokenService
{
    public LoginResponse Emitir(Usuario usuario)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(clock.GetUtcNow().ToUnixTimeSeconds());
        var expires = now.AddHours(8);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            Subject = new ClaimsIdentity([
                new Claim("sub", usuario.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim("name", usuario.Nombre),
                new Claim("role", usuario.Rol.ToString())]),
            SigningCredentials = new SigningCredentials(settings.SigningKey, SecurityAlgorithms.HmacSha256)
        });

        return new LoginResponse(token, expires, usuario.Rol);
    }
}
