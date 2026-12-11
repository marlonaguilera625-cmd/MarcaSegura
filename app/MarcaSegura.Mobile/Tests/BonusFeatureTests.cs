using System.Text;
using Asistencia.Application;
using Asistencia.Domain;
using MarcaSegura.Mobile.Services;
using MarcaSegura.Mobile.ViewModels;

namespace MarcaSegura.Mobile.Tests;

public sealed class BonusFeatureTests
{
    [Theory]
    [InlineData("Ana, \"Méndez\"", "\"Ana, \"\"Méndez\"\"\"")]
    [InlineData("  =2+2", "\"'  =2+2\"")]
    [InlineData("@SUM(A1)", "\"'@SUM(A1)\"")]
    [InlineData("\tcontenido", "\"'\tcontenido\"")]
    [InlineData("Línea\nsiguiente", "\"Línea\nsiguiente\"")]
    public void CsvPreservesDataAndNeutralizesSpreadsheetFormulas(string employee, string field)
    {
        var bytes = AttendanceCsv.Encode([new(1, employee, new DateOnly(2026, 12, 10), 2, 1, 7.25, 1, 0)]);
        Assert.Equal(new byte[] { 239, 187, 191 }, bytes[..3]);
        var csv = Encoding.UTF8.GetString(bytes[3..]);
        Assert.Contains("Llegadas tardías", csv);
        Assert.EndsWith($"{field},2026-12-10,2,1,7.25,1,0\r\n", csv);
    }

    [Fact]
    public void CloudProfilesSeparateQueuesAndSessionsAndPreserveLocalFiles()
    {
        const string name = "asistencia.db3";
        Assert.Equal(name, EnvironmentStorage.ForApi(new Uri("https://localhost:7297/"), name));
        Assert.Equal(name, EnvironmentStorage.ForApi(new Uri("http://10.0.2.2:5073/"), name));
        var first = EnvironmentStorage.ForApi(new Uri("https://a.example/"), name);
        Assert.NotEqual(name, first);
        Assert.NotEqual(first, EnvironmentStorage.ForApi(new Uri("https://b.example/"), name));
        Assert.Equal(first, EnvironmentStorage.ForApi(new Uri("https://A.example/"), name));
    }

    [Theory]
    [InlineData(AttendanceConfirmationResult.Cancelled, "cancelada")]
    [InlineData(AttendanceConfirmationResult.Rejected, "no se reconoció")]
    [InlineData(AttendanceConfirmationResult.Locked, "bloqueó")]
    [InlineData(AttendanceConfirmationResult.NotEnrolled, "Registra")]
    [InlineData(AttendanceConfirmationResult.Unavailable, "no está disponible")]
    public async Task NegativeBiometricOutcomeDoesNotOpenSqliteOrUseApi(AttendanceConfirmationResult outcome, string expected)
    {
        var site = new SitioResponse(1, "Sitio sintético", "", 0, 0, 100,
            new TimeOnly(8, 0), new TimeOnly(17, 0), 10, true);
        var session = new SessionState(new MemoryStorage());
        await session.SaveAsync(new Session(
            OfflineSessionTests.Login(1, DateTimeOffset.UtcNow.AddHours(2)),
            new PerfilResponse(1, "fixture", "Empleado sintético", Rol.Empleado, site)));
        var databaseTouched = false;
        var store = new AttendanceStore(() =>
        {
            databaseTouched = true;
            throw new InvalidOperationException("SQLite no debe abrirse.");
        });
        var confirmation = new FakeConfirmation(outcome);
        var model = new ConfirmationModel(session, store, null!, new SyntheticCapture(), new Navigation(session), confirmation);
        model.ApplyQueryAttributes(new Dictionary<string, object> { ["site"] = site, ["type"] = TipoMarcacion.Entrada });
        await model.PhotoCommand.ExecuteAsync(null);
        await model.ConfirmCommand.ExecuteAsync(null);

        Assert.Equal(1, confirmation.Attempts);
        Assert.False(databaseTouched);
        Assert.True(model.HasPhoto);
        Assert.Contains(expected, model.Message);
    }

    private sealed class MemoryStorage : ISecureStorage
    {
        private readonly Dictionary<string, string> values = new();
        public Task<string?> GetAsync(string key) => Task.FromResult(values.GetValueOrDefault(key));
        public Task SetAsync(string key, string value) { values[key] = value; return Task.CompletedTask; }
        public bool Remove(string key) => values.Remove(key);
        public void RemoveAll() => values.Clear();
    }

    private sealed class SyntheticCapture : IDeviceCapture
    {
        public Task<Position> LocateAsync(SitioResponse site, Action<string>? diagnostic = null) =>
            Task.FromResult(new Position(new Location(0, 0), 10, 0, true));
        public Task<byte[]?> CaptureAsync() => Task.FromResult<byte[]?>([1, 2, 3]);
    }

    private sealed class FakeConfirmation(AttendanceConfirmationResult result) : IAttendanceConfirmation
    {
        public bool IsRequired => true;
        public int Attempts { get; private set; }
        public Task<AttendanceConfirmationResult> ConfirmAsync()
        {
            Attempts++;
            return Task.FromResult(result);
        }
    }
}
