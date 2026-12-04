using Asistencia.Application;
using Asistencia.Application.Security;
using Asistencia.Infrastructure.Persistence;
using Asistencia.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Asistencia.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Asistencia");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Configura ConnectionStrings:Asistencia.");
        }

        services.AddDbContext<AsistenciaDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IPasswordService, IdentityPasswordService>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<ISitioRepository, SitioRepository>();
        services.AddScoped<IMarcacionRepository, MarcacionRepository>();
        services.AddScoped<ISupervisorRepository, SupervisorRepository>();
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<DemoSeed>();
        return services;
    }
}
