using System.Security.Cryptography;
using Asistencia.Api.Security;
using Asistencia.Application;
using Asistencia.Domain;
using Asistencia.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Asistencia.Tests;

public class ApiAuthenticationTests
{
    [Fact]
    public async Task ElTokenEmitidoSeValidaConNombreRolYVigenciaDeOchoHoras()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Asistencia"] = "Server=localhost;Database=AsistenciaTests;Integrated Security=True",
            ["Jwt:Issuer"] = "emisor",
            ["Jwt:Audience"] = "audiencia",
            ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
        }).Build();
        using var provider = new ServiceCollection().AddLogging().AddInfrastructure(configuration)
            .AddApiAuthentication(configuration).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var tokenService = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var login = tokenService.Emitir(new Usuario("supervisor", "Nombre de prueba", "hash", Rol.Supervisor, null));
        var handler = new JsonWebTokenHandler();
        var result = await handler.ValidateTokenAsync(login.Token, options.TokenValidationParameters);
        var token = handler.ReadJsonWebToken(login.Token);

        Assert.True(result.IsValid);
        Assert.Equal("Nombre de prueba", result.ClaimsIdentity.Name);
        Assert.Equal("Supervisor", result.ClaimsIdentity.FindFirst(result.ClaimsIdentity.RoleClaimType)?.Value);
        Assert.Equal(TimeSpan.FromHours(8), token.ValidTo - token.IssuedAt);
        Assert.Equal(login.Vencimiento.UtcDateTime, token.ValidTo);
    }

    [Theory]
    [InlineData("valid", true)]
    [InlineData("issuer", false)]
    [InlineData("audience", false)]
    [InlineData("expired", false)]
    [InlineData("signature", false)]
    public async Task ValidatesConfiguredJwtParameters(string scenario, bool expected)
    {
        var key = RandomNumberGenerator.GetBytes(32);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Issuer"] = "emisor",
            ["Jwt:Audience"] = "audiencia",
            ["Jwt:SigningKey"] = Convert.ToBase64String(key)
        }).Build();
        using var provider = new ServiceCollection().AddLogging()
            .AddApiAuthentication(configuration).BuildServiceProvider();
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
        var now = DateTime.UtcNow;
        var handler = new JsonWebTokenHandler();
        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = scenario == "issuer" ? "otro" : "emisor",
            Audience = scenario == "audience" ? "otra" : "audiencia",
            IssuedAt = now.AddMinutes(-5),
            NotBefore = now.AddMinutes(-5),
            Expires = scenario == "expired" ? now.AddMinutes(-2) : now.AddMinutes(5),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(scenario == "signature" ? RandomNumberGenerator.GetBytes(32) : key),
                SecurityAlgorithms.HmacSha256)
        });

        var result = await handler.ValidateTokenAsync(token, options.TokenValidationParameters);

        Assert.Equal(expected, result.IsValid);
    }
}
