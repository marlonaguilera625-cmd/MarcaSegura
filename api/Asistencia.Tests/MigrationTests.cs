using Asistencia.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Asistencia.Tests;

public sealed class MigrationTests
{
    [Fact]
    public void LaMigracionCoincideConElModeloYGeneraSqlSinConexion()
    {
        var options = new DbContextOptionsBuilder<AsistenciaDbContext>().UseSqlServer().Options;
        using var db = new AsistenciaDbContext(options);

        Assert.False(db.Database.HasPendingModelChanges());
        var script = db.GetService<IMigrator>().GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);
        Assert.Contains("CREATE TABLE [Sitios]", script);
        Assert.Contains("CREATE TABLE [Usuarios]", script);
        Assert.Contains("CREATE TABLE [Marcaciones]", script);
        Assert.DoesNotContain("DROP TABLE", script);
    }
}
