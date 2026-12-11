using System.Data.Common;
using System.Security.Cryptography;
using Asistencia.Application;
using Asistencia.Domain;
using Asistencia.Infrastructure;
using Asistencia.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Asistencia.Tests;

public sealed class SiteActivitySqlTests
{
    private const string Instance = @"(localdb)\MarcaSeguraBloque03";
    private const string EngineVariable = "MARCASEGURA_D10_TEST_ENGINE";

    [LocalDbFact]
    public Task D10_15_AcceptanceWinsBeforeDeactivation() => VerifyOrderAsync(markFirst: true);

    [LocalDbFact]
    public Task D10_16_DeactivationWinsBeforeAcceptance() => VerifyOrderAsync(markFirst: false);

    private static async Task VerifyOrderAsync(bool markFirst)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var ct = timeout.Token;
        var engine = Environment.GetEnvironmentVariable(EngineVariable)!;
        Assert.Matches("^LOCALDB#[0-9A-Fa-f]+$", engine);
        var catalog = $"MarcaSegura_B03_{Guid.NewGuid():N}";
        var connection = new SqlConnectionStringBuilder
        {
            DataSource = Instance, InitialCatalog = "master", IntegratedSecurity = true,
            TrustServerCertificate = true, ConnectTimeout = 5, Pooling = false
        };
        await using (var master = new SqlConnection(connection.ConnectionString))
        {
            await master.OpenAsync(ct);
            GuardIdentity(master, null, engine, "master");
            await using var check = master.CreateCommand();
            check.CommandText = "SELECT DB_ID(@catalog)";
            check.Parameters.AddWithValue("@catalog", catalog);
            Assert.Equal(DBNull.Value, await check.ExecuteScalarAsync(ct));
        }
        connection.InitialCatalog = catalog;
        var gates = new SqlGates(engine, catalog);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Asistencia"] = connection.ConnectionString
        }).Build();
        await using var services = new ServiceCollection().AddInfrastructure(config)
            .AddDbContext<AsistenciaDbContext>(options => options.AddInterceptors(gates))
            .AddScoped<MarcacionService>().AddScoped<SitioService>().BuildServiceProvider();
        await using var setup = services.CreateAsyncScope();
        var db = setup.ServiceProvider.GetRequiredService<AsistenciaDbContext>();
        var effective = new SqlConnectionStringBuilder(db.Database.GetDbConnection().ConnectionString);
        Assert.Equal(Instance, effective.DataSource);
        Assert.Equal(catalog, effective.InitialCatalog);
        Assert.True(effective.IntegratedSecurity);
        gates.Creating = true;
        try { Assert.True(await db.Database.EnsureCreatedAsync(ct)); }
        finally { gates.Creating = false; }
        await setup.ServiceProvider.GetRequiredService<DemoSeed>()
            .AplicarAsync(Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)), ct);
        var user = await db.Usuarios.AsNoTracking().Include(u => u.SitioAsignado)
            .SingleAsync(u => u.NombreUsuario == "empleado2", ct);
        var site = user.SitioAsignado!;
        var request = new CrearMarcacionRequest
        {
            Id = Guid.NewGuid(), SitioId = site.Id, Tipo = TipoMarcacion.Entrada,
            FechaHoraDispositivo = DateTime.UtcNow, Latitud = site.Latitud, Longitud = site.Longitud,
            PrecisionMetros = 10, SelfieBase64 = Convert.ToBase64String([0xff, 0xd8, 0xff, 0xd9])
        };
        var deactivate = new ActualizarSitioRequest
        {
            Nombre = site.Nombre, Direccion = site.Direccion, Latitud = site.Latitud,
            Longitud = site.Longitud, RadioMetros = site.RadioMetros, HoraEntrada = site.HoraEntrada,
            HoraSalida = site.HoraSalida, ToleranciaMin = site.ToleranciaMin, Activo = false
        };
        await using var createScope = services.CreateAsyncScope();
        await using var writeScope = services.CreateAsyncScope();
        var marks = createScope.ServiceProvider.GetRequiredService<MarcacionService>();
        var sites = writeScope.ServiceProvider.GetRequiredService<SitioService>();
        var writeDb = writeScope.ServiceProvider.GetRequiredService<AsistenciaDbContext>();
        gates.MarkCommand = markFirst ? "INSERT INTO [Marcaciones]" : "FROM dbo.Sitios WITH (HOLDLOCK";
        var markTask = marks.CrearAsync(user.Id, request, ct);
        var postSession = await gates.MarkArrived.Task.WaitAsync(ct);

        if (markFirst)
        {
            var updateTask = sites.ActualizarAsync(site.Id, deactivate, ct);
            try
            {
                var putSession = await gates.UpdateArrived.Task.WaitAsync(ct);
                await WaitForBlockingAsync(connection.ConnectionString, engine, catalog, putSession, postSession, ct);
            }
            finally { gates.ReleaseMark.TrySetResult(); }
            Assert.Equal(RegistroMarcacion.Creada, (await markTask).Estado);
            Assert.Equal(CambioSitio.Aplicado, (await updateTask).Estado);
        }
        else
        {
            await using var tx = await writeDb.Database.BeginTransactionAsync(ct);
            try
            {
                Assert.Equal(CambioSitio.Aplicado, (await sites.ActualizarAsync(site.Id, deactivate, ct)).Estado);
                var putSession = await gates.UpdateArrived.Task.WaitAsync(ct);
                gates.ReleaseMark.TrySetResult();
                await WaitForBlockingAsync(connection.ConnectionString, engine, catalog, postSession, putSession, ct);
                await tx.CommitAsync(ct);
            }
            finally { gates.ReleaseMark.TrySetResult(); }
            Assert.Equal(RegistroMarcacion.SitioInactivo, (await markTask).Estado);
        }

        Assert.False(await db.Sitios.Where(s => s.Id == site.Id).Select(s => s.Activo).SingleAsync(ct));
        Assert.Equal(site.Id, await db.Usuarios.Where(u => u.Id == user.Id).Select(u => u.SitioAsignadoId).SingleAsync(ct));
        Assert.Equal(markFirst ? 1 : 0, await db.Marcaciones.CountAsync(ct));
        Assert.Equal(markFirst ? RegistroMarcacion.Duplicada : RegistroMarcacion.SitioInactivo,
            (await marks.CrearAsync(user.Id, request, ct)).Estado);
        Assert.Equal(markFirst, (await marks.ObtenerAsync(request.Id!.Value, user.Id, ct)) is not null);
        Assert.Null(await marks.ObtenerAsync(request.Id.Value, user.Id + 1, ct));
        Assert.Equal(CambioSitio.Aplicado, (await sites.ActualizarAsync(site.Id, deactivate with { Activo = true }, ct)).Estado);
        var next = request with { Id = Guid.NewGuid(), Tipo = markFirst ? TipoMarcacion.Salida : TipoMarcacion.Entrada,
            FechaHoraDispositivo = request.FechaHoraDispositivo!.Value.AddSeconds(1) };
        Assert.Equal(RegistroMarcacion.Creada, (await marks.CrearAsync(user.Id, next, ct)).Estado);
        Assert.Equal(markFirst ? 2 : 1, await db.Marcaciones.Select(m => m.Id).Distinct().CountAsync(ct));
        Assert.False(await db.Marcaciones.AnyAsync(m => !db.Sitios.Any(s => s.Id == m.SitioId)
            || !db.Usuarios.Any(u => u.Id == m.EmpleadoId), ct));
        Assert.False(await db.Usuarios.AnyAsync(u => u.SitioAsignadoId != null
            && !db.Sitios.Any(s => s.Id == u.SitioAsignadoId), ct));
    }

    private static async Task WaitForBlockingAsync(string connection, string engine, string catalog,
        int waiter, int blocker, CancellationToken ct)
    {
        await using var observer = new SqlConnection(connection);
        await observer.OpenAsync(ct);
        GuardIdentity(observer, null, engine, catalog);
        await using var query = observer.CreateCommand();
        query.CommandText = """
            SELECT COUNT(*) FROM sys.dm_exec_requests
            WHERE session_id=@waiter AND blocking_session_id=@blocker AND wait_type LIKE N'LCK[_]M[_]%'
            """;
        query.Parameters.AddWithValue("@waiter", waiter);
        query.Parameters.AddWithValue("@blocker", blocker);
        using var window = CancellationTokenSource.CreateLinkedTokenSource(ct);
        window.CancelAfter(TimeSpan.FromSeconds(8));
        while ((int)(await query.ExecuteScalarAsync(window.Token))! != 1)
            await Task.Delay(50, window.Token);
    }

    private static void GuardIdentity(DbConnection connection, DbTransaction? tx, string engine, string catalog)
    {
        using var check = connection.CreateCommand();
        check.Transaction = tx;
        check.CommandTimeout = 5;
        check.CommandText = "SELECT CONVERT(nvarchar(128), SERVERPROPERTY('InstanceName')), CONVERT(int, SERVERPROPERTY('IsLocalDB')), DB_NAME()";
        using var read = check.ExecuteReader();
        if (!read.Read() || read.GetString(0) != engine || read.GetInt32(1) != 1 || read.GetString(2) != catalog)
            throw new InvalidOperationException("Destino SQL de prueba no autorizado.");
    }

    public sealed class LocalDbFactAttribute : FactAttribute
    {
        public LocalDbFactAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(EngineVariable)))
                Skip = "Requiere la instancia LocalDB desechable MarcaSeguraBloque03 y su identidad de motor.";
        }
    }

    private sealed class SqlGates(string engine, string catalog) : DbCommandInterceptor
    {
        public bool Creating { get; set; }
        public string? MarkCommand { get; set; }
        public TaskCompletionSource<int> MarkArrived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<int> UpdateArrived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseMark { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private void Check(DbCommand command)
        {
            var connection = command.Connection!;
            if (connection.Database == "master")
            {
                var sql = command.CommandText.TrimStart();
                if (!Creating || !sql.Contains($"[{catalog}]", StringComparison.OrdinalIgnoreCase)
                    || !(sql.StartsWith("CREATE DATABASE", StringComparison.OrdinalIgnoreCase)
                        || sql.StartsWith("IF SERVERPROPERTY", StringComparison.OrdinalIgnoreCase)
                        || sql.StartsWith("ALTER DATABASE", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Comando no autorizado en master.");
                GuardIdentity(connection, command.Transaction, engine, "master");
                return;
            }
            GuardIdentity(connection, command.Transaction, engine, catalog);
        }

        private async Task ObserveAsync(DbCommand command, CancellationToken ct)
        {
            Check(command);
            var pid = ((SqlConnection)command.Connection!).ServerProcessId;
            if (command.CommandText.Contains("UPDATE [Sitios]", StringComparison.OrdinalIgnoreCase))
                UpdateArrived.TrySetResult(pid);
            if (MarkCommand is { } text && command.CommandText.Contains(text, StringComparison.OrdinalIgnoreCase)
                && MarkArrived.TrySetResult(pid))
                await ReleaseMark.Task.WaitAsync(ct);
        }

        public override InterceptionResult<int> NonQueryExecuting(DbCommand c, CommandEventData e, InterceptionResult<int> r)
        { Check(c); return r; }
        public override InterceptionResult<object> ScalarExecuting(DbCommand c, CommandEventData e, InterceptionResult<object> r)
        { Check(c); return r; }
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand c, CommandEventData e, InterceptionResult<DbDataReader> r)
        { Check(c); return r; }
        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand c, CommandEventData e,
            InterceptionResult<int> r, CancellationToken ct = default)
        { await ObserveAsync(c, ct); return r; }
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand c, CommandEventData e,
            InterceptionResult<DbDataReader> r, CancellationToken ct = default)
        { await ObserveAsync(c, ct); return r; }
        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand c, CommandEventData e,
            InterceptionResult<object> r, CancellationToken ct = default)
        { Check(c); return ValueTask.FromResult(r); }
    }
}
