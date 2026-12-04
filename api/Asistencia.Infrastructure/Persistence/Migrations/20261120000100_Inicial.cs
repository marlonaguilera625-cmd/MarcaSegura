using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Asistencia.Infrastructure.Persistence.Migrations;

[DbContext(typeof(AsistenciaDbContext))]
[Migration("20261120000100_Inicial")]
public sealed class Inicial : Migration
{
    protected override void Up(MigrationBuilder migration)
    {
        migration.CreateTable(
            name: "Sitios",
            columns: table => new
            {
                Id = table.Column<int>("int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                Nombre = table.Column<string>("nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_CI_AS"),
                Direccion = table.Column<string>("nvarchar(250)", maxLength: 250, nullable: false),
                Latitud = table.Column<double>("float", nullable: false),
                Longitud = table.Column<double>("float", nullable: false),
                RadioMetros = table.Column<int>("int", nullable: false),
                HoraEntrada = table.Column<TimeOnly>("time", nullable: false),
                HoraSalida = table.Column<TimeOnly>("time", nullable: false),
                ToleranciaMin = table.Column<int>("int", nullable: false),
                Activo = table.Column<bool>("bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sitios", s => s.Id);
                table.CheckConstraint("CK_Sitios_Geocerca",
                    "[Latitud] BETWEEN -90 AND 90 AND [Longitud] BETWEEN -180 AND 180 AND [RadioMetros] BETWEEN 50 AND 500");
                table.CheckConstraint("CK_Sitios_Horario", "[HoraSalida] > [HoraEntrada] AND [ToleranciaMin] BETWEEN 0 AND 30");
            });

        migration.CreateTable(
            name: "Usuarios",
            columns: table => new
            {
                Id = table.Column<int>("int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                NombreUsuario = table.Column<string>("nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_CI_AS"),
                Nombre = table.Column<string>("nvarchar(150)", maxLength: 150, nullable: false),
                PasswordHash = table.Column<string>("nvarchar(512)", maxLength: 512, nullable: false),
                Rol = table.Column<string>("nvarchar(20)", maxLength: 20, nullable: false),
                SitioAsignadoId = table.Column<int>("int", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Usuarios", u => u.Id);
                table.ForeignKey("FK_Usuarios_Sitios_SitioAsignadoId", u => u.SitioAsignadoId, "Sitios", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_Usuarios_RolSitio",
                    "[Rol] = 'Supervisor' OR ([Rol] = 'Empleado' AND [SitioAsignadoId] IS NOT NULL)");
            });

        migration.CreateTable(
            name: "Marcaciones",
            columns: table => new
            {
                Id = table.Column<Guid>("uniqueidentifier", nullable: false),
                EmpleadoId = table.Column<int>("int", nullable: false),
                SitioId = table.Column<int>("int", nullable: false),
                Tipo = table.Column<string>("nvarchar(10)", maxLength: 10, nullable: false),
                FechaHoraDispositivo = table.Column<DateTime>("datetime2", nullable: false),
                FechaHoraServidor = table.Column<DateTime>("datetime2", nullable: false),
                Latitud = table.Column<double>("float", nullable: false),
                Longitud = table.Column<double>("float", nullable: false),
                PrecisionMetros = table.Column<double>("float", nullable: false),
                DistanciaSitioM = table.Column<int>("int", nullable: false),
                DentroGeocerca = table.Column<bool>("bit", nullable: false),
                LlegadaTarde = table.Column<bool>("bit", nullable: false),
                SelfieBase64 = table.Column<string>("nvarchar(max)", nullable: false),
                Observacion = table.Column<string>("nvarchar(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Marcaciones", m => m.Id);
                table.ForeignKey("FK_Marcaciones_Usuarios_EmpleadoId", m => m.EmpleadoId, "Usuarios", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_Marcaciones_Sitios_SitioId", m => m.SitioId, "Sitios", "Id",
                    onDelete: ReferentialAction.Restrict);
                table.CheckConstraint("CK_Marcaciones_Precision", "[PrecisionMetros] BETWEEN 0 AND 100");
                table.CheckConstraint("CK_Marcaciones_Observacion",
                    "[DentroGeocerca] = 1 OR ([Observacion] IS NOT NULL AND LEN([Observacion]) > 0)");
            });

        migration.CreateIndex("IX_Sitios_Nombre", "Sitios", "Nombre", unique: true);
        migration.CreateIndex("IX_Usuarios_NombreUsuario", "Usuarios", "NombreUsuario", unique: true);
        migration.CreateIndex("IX_Usuarios_SitioAsignadoId", "Usuarios", "SitioAsignadoId");
        migration.CreateIndex("IX_Marcaciones_SitioId", "Marcaciones", "SitioId");
        migration.CreateIndex("IX_Marcaciones_EmpleadoId_FechaHoraDispositivo", "Marcaciones",
            new[] { "EmpleadoId", "FechaHoraDispositivo" });
        migration.CreateIndex("IX_Marcaciones_EmpleadoId_FechaHoraServidor", "Marcaciones",
            new[] { "EmpleadoId", "FechaHoraServidor" });
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => ModeloInicial.Build(modelBuilder);

    protected override void Down(MigrationBuilder migration) =>
        throw new NotSupportedException("La reversión de la migración inicial requiere un plan explícito de conservación de datos.");
}
