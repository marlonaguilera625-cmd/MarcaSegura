using Asistencia.Application.Security;
using Asistencia.Infrastructure;
using Asistencia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Asistencia.Tests;

public class InfrastructureTests
{
    [Fact]
    public void ConfiguresSqlServerAndVerifiesSaltedPasswords()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Asistencia"] = "Server=localhost;Database=AsistenciaTests;Integrated Security=True"
            }).Build();
        using var provider = new ServiceCollection().AddInfrastructure(configuration).BuildServiceProvider();
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;

        Assert.True(services.GetRequiredService<AsistenciaDbContext>().Database.IsSqlServer());

        var passwords = services.GetRequiredService<IPasswordService>();
        const string password = "una contraseña de prueba";
        var hash = passwords.Hash(password);

        Assert.NotEqual(password, hash);
        Assert.NotEqual(hash, passwords.Hash(password));
        Assert.Equal(PasswordCheck.Success, passwords.Verify(password, hash));
        Assert.Equal(PasswordCheck.Failed, passwords.Verify("otra contraseña", hash));
        Assert.Equal(PasswordCheck.Failed, passwords.Verify(password, "hash inválido"));
    }
}
