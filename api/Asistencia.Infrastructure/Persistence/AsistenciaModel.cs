using Asistencia.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Asistencia.Infrastructure.Persistence;

internal sealed class SitioConfiguration : IEntityTypeConfiguration<Sitio>
{
    public void Configure(EntityTypeBuilder<Sitio> entity)
    {
        entity.ToTable("Sitios", table =>
        {
            table.HasCheckConstraint("CK_Sitios_Geocerca",
                "[Latitud] BETWEEN -90 AND 90 AND [Longitud] BETWEEN -180 AND 180 AND [RadioMetros] BETWEEN 50 AND 500");
            table.HasCheckConstraint("CK_Sitios_Horario",
                "[HoraSalida] > [HoraEntrada] AND [ToleranciaMin] BETWEEN 0 AND 30");
        });
        entity.HasKey(s => s.Id);
        entity.Property(s => s.Nombre).HasMaxLength(100).UseCollation("Latin1_General_100_CI_AS").IsRequired();
        entity.HasIndex(s => s.Nombre).IsUnique();
        entity.Property(s => s.Direccion).HasMaxLength(250).IsRequired();
    }
}

internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> entity)
    {
        entity.ToTable("Usuarios", table => table.HasCheckConstraint("CK_Usuarios_RolSitio",
            "[Rol] = 'Supervisor' OR ([Rol] = 'Empleado' AND [SitioAsignadoId] IS NOT NULL)"));
        entity.HasKey(u => u.Id);
        entity.Property(u => u.NombreUsuario).HasMaxLength(100).UseCollation("Latin1_General_100_CI_AS").IsRequired();
        entity.HasIndex(u => u.NombreUsuario).IsUnique();
        entity.Property(u => u.Nombre).HasMaxLength(150).IsRequired();
        entity.Property(u => u.PasswordHash).HasMaxLength(512).IsRequired();
        entity.Property(u => u.Rol).HasConversion<string>().HasMaxLength(20);
        entity.HasOne(u => u.SitioAsignado).WithMany().HasForeignKey(u => u.SitioAsignadoId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class MarcacionConfiguration : IEntityTypeConfiguration<Marcacion>
{
    public void Configure(EntityTypeBuilder<Marcacion> entity)
    {
        entity.ToTable("Marcaciones", table =>
        {
            table.HasCheckConstraint("CK_Marcaciones_Precision", "[PrecisionMetros] BETWEEN 0 AND 100");
            table.HasCheckConstraint("CK_Marcaciones_Observacion",
                "[DentroGeocerca] = 1 OR ([Observacion] IS NOT NULL AND LEN([Observacion]) > 0)");
        });
        entity.HasKey(m => m.Id);
        entity.Property(m => m.Id).ValueGeneratedNever();
        entity.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(10);
        entity.Property(m => m.FechaHoraDispositivo).HasConversion(
            utc => utc, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        entity.Property(m => m.FechaHoraServidor).HasConversion(
            utc => utc, value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
        entity.Property(m => m.SelfieBase64).HasColumnType("nvarchar(max)").IsRequired();
        entity.Property(m => m.Observacion).HasMaxLength(300);
        entity.HasOne(m => m.Empleado).WithMany().HasForeignKey(m => m.EmpleadoId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasOne(m => m.Sitio).WithMany().HasForeignKey(m => m.SitioId)
            .OnDelete(DeleteBehavior.Restrict);
        entity.HasIndex(m => new { m.EmpleadoId, m.FechaHoraDispositivo });
        entity.HasIndex(m => new { m.EmpleadoId, m.FechaHoraServidor });
    }
}
