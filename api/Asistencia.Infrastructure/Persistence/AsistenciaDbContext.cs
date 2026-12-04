using Asistencia.Domain;
using Microsoft.EntityFrameworkCore;

namespace Asistencia.Infrastructure.Persistence;

public sealed class AsistenciaDbContext(DbContextOptions<AsistenciaDbContext> options)
    : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Sitio> Sitios => Set<Sitio>();
    public DbSet<Marcacion> Marcaciones => Set<Marcacion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new SitioConfiguration());
        modelBuilder.ApplyConfiguration(new UsuarioConfiguration());
        modelBuilder.ApplyConfiguration(new MarcacionConfiguration());
    }
}
