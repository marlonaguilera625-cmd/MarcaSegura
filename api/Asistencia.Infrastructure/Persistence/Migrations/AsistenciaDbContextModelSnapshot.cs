using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Asistencia.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AsistenciaDbContext))]
public sealed class AsistenciaDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder) => ModeloInicial.Build(modelBuilder);
}

// Estado histórico fijo de la migración inicial.
internal static class ModeloInicial
{
    public static void Build(ModelBuilder model)
    {
        model.HasAnnotation("ProductVersion", "10.0.15").HasAnnotation("Relational:MaxIdentifierLength", 128);
        model.UseIdentityColumns();
        const string sitio = "Asistencia.Domain.Sitio";
        const string usuario = "Asistencia.Domain.Usuario";
        const string marcacion = "Asistencia.Domain.Marcacion";

        model.Entity(sitio, e =>
        {
            e.Property<int>("Id").HasColumnType("int").UseIdentityColumn();
            e.Property<string>("Nombre").HasMaxLength(100).HasColumnType("nvarchar(100)")
                .UseCollation("Latin1_General_100_CI_AS").IsRequired();
            e.Property<string>("Direccion").HasMaxLength(250).HasColumnType("nvarchar(250)").IsRequired();
            e.Property<double>("Latitud").HasColumnType("float");
            e.Property<double>("Longitud").HasColumnType("float");
            e.Property<int>("RadioMetros").HasColumnType("int");
            e.Property<TimeOnly>("HoraEntrada").HasColumnType("time");
            e.Property<TimeOnly>("HoraSalida").HasColumnType("time");
            e.Property<int>("ToleranciaMin").HasColumnType("int");
            e.Property<bool>("Activo").HasColumnType("bit");
            e.HasKey("Id");
            e.HasIndex("Nombre").IsUnique();
            e.ToTable("Sitios", t =>
            {
                t.HasCheckConstraint("CK_Sitios_Geocerca",
                    "[Latitud] BETWEEN -90 AND 90 AND [Longitud] BETWEEN -180 AND 180 AND [RadioMetros] BETWEEN 50 AND 500");
                t.HasCheckConstraint("CK_Sitios_Horario", "[HoraSalida] > [HoraEntrada] AND [ToleranciaMin] BETWEEN 0 AND 30");
            });
        });

        model.Entity(usuario, e =>
        {
            e.Property<int>("Id").HasColumnType("int").UseIdentityColumn();
            e.Property<string>("NombreUsuario").HasMaxLength(100).HasColumnType("nvarchar(100)")
                .UseCollation("Latin1_General_100_CI_AS").IsRequired();
            e.Property<string>("Nombre").HasMaxLength(150).HasColumnType("nvarchar(150)").IsRequired();
            e.Property<string>("PasswordHash").HasMaxLength(512).HasColumnType("nvarchar(512)").IsRequired();
            e.Property<string>("Rol").HasMaxLength(20).HasColumnType("nvarchar(20)").IsRequired();
            e.Property<int?>("SitioAsignadoId").HasColumnType("int");
            e.HasKey("Id");
            e.HasIndex("NombreUsuario").IsUnique();
            e.HasIndex("SitioAsignadoId");
            e.HasOne(sitio, "SitioAsignado").WithMany().HasForeignKey("SitioAsignadoId").OnDelete(DeleteBehavior.Restrict);
            e.ToTable("Usuarios", t => t.HasCheckConstraint("CK_Usuarios_RolSitio",
                "[Rol] = 'Supervisor' OR ([Rol] = 'Empleado' AND [SitioAsignadoId] IS NOT NULL)"));
        });

        model.Entity(marcacion, e =>
        {
            e.Property<Guid>("Id").HasColumnType("uniqueidentifier").ValueGeneratedNever();
            e.Property<int>("EmpleadoId").HasColumnType("int");
            e.Property<int>("SitioId").HasColumnType("int");
            e.Property<string>("Tipo").HasMaxLength(10).HasColumnType("nvarchar(10)").IsRequired();
            e.Property<DateTime>("FechaHoraDispositivo").HasColumnType("datetime2");
            e.Property<DateTime>("FechaHoraServidor").HasColumnType("datetime2");
            e.Property<double>("Latitud").HasColumnType("float");
            e.Property<double>("Longitud").HasColumnType("float");
            e.Property<double>("PrecisionMetros").HasColumnType("float");
            e.Property<int>("DistanciaSitioM").HasColumnType("int");
            e.Property<bool>("DentroGeocerca").HasColumnType("bit");
            e.Property<bool>("LlegadaTarde").HasColumnType("bit");
            e.Property<string>("SelfieBase64").HasColumnType("nvarchar(max)").IsRequired();
            e.Property<string>("Observacion").HasMaxLength(300).HasColumnType("nvarchar(300)");
            e.HasKey("Id");
            e.HasIndex("SitioId");
            e.HasIndex("EmpleadoId", "FechaHoraDispositivo");
            e.HasIndex("EmpleadoId", "FechaHoraServidor");
            e.HasOne(usuario, "Empleado").WithMany().HasForeignKey("EmpleadoId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            e.HasOne(sitio, "Sitio").WithMany().HasForeignKey("SitioId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            e.ToTable("Marcaciones", t =>
            {
                t.HasCheckConstraint("CK_Marcaciones_Precision", "[PrecisionMetros] BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_Marcaciones_Observacion",
                    "[DentroGeocerca] = 1 OR ([Observacion] IS NOT NULL AND LEN([Observacion]) > 0)");
            });
        });
    }
}
