using Asistencia.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Asistencia.Api.Security;

public static class ApiAuthentication
{
    public static IServiceCollection AddApiAuthentication(
        this IServiceCollection services, IConfiguration configuration)
    {
        var issuer = configuration["Jwt:Issuer"];
        var audience = configuration["Jwt:Audience"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException("Configura Jwt:Issuer y Jwt:Audience.");
        }

        Span<byte> decodedKey = stackalloc byte[32];
        if (!Convert.TryFromBase64String(configuration["Jwt:SigningKey"] ?? "", decodedKey, out var length)
            || length != decodedKey.Length)
        {
            throw new InvalidOperationException("Configura Jwt:SigningKey con 32 bytes aleatorios codificados en Base64.");
        }

        var signingKey = new SymmetricSecurityKey(decodedKey.ToArray());
        services.AddSingleton(new JwtSettings(issuer, audience, signingKey));
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.IncludeErrorDetails = false;
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = issuer,
                    ValidateAudience = true,
                    ValidAudience = audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    RequireSignedTokens = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = "name",
                    RoleClaimType = "role"
                };
            });

        return services;
    }
}
