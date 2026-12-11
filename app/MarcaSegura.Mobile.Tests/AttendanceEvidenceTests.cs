using Asistencia.Application;
using Asistencia.Domain;
using MarcaSegura.Mobile.Services;
using SQLite;
using System.Net;
using System.Text.Json;

namespace MarcaSegura.Mobile.Tests;

public sealed partial class ViewModelTests
{
    private const string SiteUnavailable = "sitio_no_disponible";
    private const string SiteInactive = "sitio_inactivo";
    private const string SiteInactiveTitle = "El sitio está inactivo. La marcación no fue aceptada.";
    private const string SiteUnavailableTitle = "El sitio ya no está disponible para registrar esta marcación.";
    private const string SyntheticSelfie = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aMb0AAAAASUVORK5CYII=";

    [Theory]
    [InlineData(SiteUnavailable, SiteUnavailableTitle)]
    [InlineData(SiteInactive, SiteInactiveTitle)]
    public async Task M01_SiteUnavailableRetainsExactEvidence(string code, string title)
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        scenario.Code = code;
        scenario.Title = title;
        await scenario.RunAsync();

        await scenario.AssertEvidenceAsync(EstadoSync.Rechazado, title);
        Assert.Equal((0, 1), Assert.Single(scenario.Outcomes));
        Assert.Equal(1, scenario.Posts);
        Assert.Equal(1, scenario.Lookups);
    }

    [Theory]
    [InlineData(SiteUnavailable, SiteUnavailableTitle)]
    [InlineData(SiteInactive, SiteInactiveTitle)]
    public async Task M02_EvidencePersistsAfterReopeningSqlite(string code, string title)
    {
        await using var scenario = await EvidenceScenario.CreateAsync(onDisk: true);
        scenario.Code = code;
        scenario.Title = title;
        await scenario.RunAsync();
        await scenario.ReopenAsync();

        await scenario.AssertEvidenceAsync(EstadoSync.Rechazado, title);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(SiteUnavailable)]
    [InlineData(SiteInactive)]
    public async Task M03_AcceptedGuidReconcilesWithoutDuplicate(string? code)
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        scenario.Code = code;
        scenario.Lookup = () => Json(scenario.Detail(Profile.Id));
        await scenario.RunAsync();
        await scenario.RunAsync();

        var row = await scenario.ReadAsync();
        Assert.Equal(EstadoSync.Sincronizado, row.EstadoSync);
        Assert.Equal(scenario.Mark.Id, row.MarkId);
        Assert.Equal(Profile.Id, row.OwnerId);
        Assert.Equal((1, 0), Assert.Single(scenario.Outcomes));
        Assert.Equal(1, scenario.Posts);
    }

    [Fact]
    public async Task M04_DifferentOwnerCannotReconcile()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        scenario.Lookup = () => Json(scenario.Detail(Profile.Id + 1));
        await Assert.ThrowsAsync<InvalidOperationException>(scenario.RunAsync);

        await scenario.AssertEvidenceAsync(EstadoSync.PendienteCrear, null);
        Assert.Empty(scenario.Outcomes);
        Assert.Empty(await scenario.Store.ReadAsync(Profile.Id + 1));
    }

    [Fact]
    public async Task M05_OtherConflictWithSameTitleKeepsLegacyBehavior()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        scenario.Code = "alternancia_invalida";
        await scenario.RunAsync();

        var row = await scenario.ReadAsync();
        Assert.Equal(EstadoSync.Rechazado, row.EstadoSync);
        Assert.Equal(SiteUnavailableTitle, row.Error);
        Assert.Null(row.Payload);
        Assert.Equal((0, 1), Assert.Single(scenario.Outcomes));
    }

    [Fact]
    public async Task M06_LegacyProblemWithoutCodeKeepsStatusAndTitle()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        scenario.Code = null;
        var error = await Assert.ThrowsAsync<ApiException>(
            () => scenario.Client.CreateAsync(ValidLogin.Token, scenario.Request));

        Assert.Equal(HttpStatusCode.Conflict, error.Status);
        Assert.Equal(SiteUnavailableTitle, error.Message);
        Assert.Null(error.BusinessCode);
    }

    [Theory]
    [InlineData(true, SiteUnavailable)]
    [InlineData(false, SiteUnavailable)]
    [InlineData(true, SiteInactive)]
    [InlineData(false, SiteInactive)]
    public async Task M07_UncertainLookupLeavesEvidencePending(bool timeout, string code)
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        scenario.Code = code;
        scenario.Lookup = () => timeout
            ? throw new TaskCanceledException("Tiempo de espera sintético")
            : new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        var feedback = await scenario.RunAsync();

        await scenario.AssertEvidenceAsync(EstadoSync.PendienteCrear, null);
        Assert.Contains("interrumpida", feedback);
        Assert.Empty(scenario.Outcomes);
        scenario.Lookup = () => new HttpResponseMessage(HttpStatusCode.NotFound);
        await scenario.RunAsync();
        await scenario.AssertEvidenceAsync(EstadoSync.Rechazado, SiteUnavailableTitle);
    }

    [Theory]
    [InlineData(SiteUnavailable)]
    [InlineData(SiteInactive)]
    public async Task M08_RejectedEvidenceIsNotResent(string code)
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        scenario.Code = code;
        await scenario.RunAsync();
        await scenario.RunAsync();

        await scenario.AssertEvidenceAsync(EstadoSync.Rechazado, SiteUnavailableTitle);
        Assert.Equal(1, scenario.Posts);
        Assert.Equal(1, scenario.Lookups);
        Assert.Equal((0, 1), Assert.Single(scenario.Outcomes));
    }

    [Fact]
    public async Task M09_DiagnosticsDoNotExposeEvidence()
    {
        await using var scenario = await EvidenceScenario.CreateAsync();
        var feedback = await scenario.RunAsync();
        var row = await scenario.ReadAsync();
        var diagnostics = new[] { feedback, row.Error! };
        Assert.All(diagnostics, message =>
        {
            Assert.DoesNotContain(SyntheticSelfie, message);
            Assert.DoesNotContain(scenario.Payload, message);
            Assert.DoesNotContain(scenario.Request.Observacion!, message);
        });
    }

    private sealed class EvidenceScenario : IAsyncDisposable
    {
        private readonly string path;
        private readonly HttpClient http;
        private readonly AttendanceSync sync;
        private SQLiteAsyncConnection connection;

        public MarcaResumen Mark { get; }
        public CrearMarcacionRequest Request { get; }
        public string Payload { get; }
        public AttendanceStore Store { get; private set; }
        public ApiClient Client { get; }
        public SessionState State { get; }
        public string? Code { get; set; } = SiteUnavailable;
        public string Title { get; set; } = SiteUnavailableTitle;
        public Func<HttpRequestMessage, Task<HttpResponseMessage>>? SendMark { get; set; }
        public Func<HttpResponseMessage> Lookup { get; set; } = () => new(HttpStatusCode.NotFound);
        public List<(int Sent, int Rejected)> Outcomes { get; } = [];
        public int Posts { get; private set; }
        public int Lookups { get; private set; }

        private EvidenceScenario(SessionState state, string path)
        {
            this.path = path;
            State = state;
            connection = new SQLiteAsyncConnection(path);
            Store = new AttendanceStore(() => connection);
            Mark = new(Guid.NewGuid(), Site.Id, TipoMarcacion.Entrada, DateTime.UtcNow, default,
                15, -88, 20, 120, false, false, "Observación sintética privada");
            Request = new()
            {
                Id = Mark.Id, SitioId = Mark.SitioId, Tipo = Mark.Tipo,
                FechaHoraDispositivo = Mark.FechaHoraDispositivo, Latitud = Mark.Latitud,
                Longitud = Mark.Longitud, PrecisionMetros = Mark.PrecisionMetros,
                Observacion = Mark.Observacion, SelfieBase64 = SyntheticSelfie
            };
            Payload = JsonSerializer.Serialize(Request, ApiClient.Json);
            http = BuildHttp(state, request =>
            {
                if (request.Method == HttpMethod.Post)
                {
                    Posts++;
                    if (SendMark is not null)
                        return SendMark(request);
                    var problem = new Dictionary<string, object> { ["status"] = 409, ["title"] = Title };
                    if (Code is not null)
                        problem["codigo"] = Code;
                    var response = Json(problem);
                    response.StatusCode = HttpStatusCode.Conflict;
                    response.Content.Headers.ContentType = new("application/problem+json");
                    return Task.FromResult(response);
                }

                if (request.RequestUri!.AbsolutePath == "/api/marcaciones/mias")
                    return Task.FromResult(Json(Array.Empty<HistorialDia>()));
                Assert.Equal($"/api/marcaciones/{Mark.Id:D}", request.RequestUri.AbsolutePath);
                Lookups++;
                return Task.FromResult(Lookup());
            });
            Client = new ApiClient(http);
            sync = new AttendanceSync(Client, Store, state, new ConnectivityStub(NetworkAccess.Internet));
            sync.Completed += (sent, rejected) => Outcomes.Add((sent, rejected));
        }

        public static async Task<EvidenceScenario> CreateAsync(bool onDisk = false)
        {
            var state = new SessionState(new MemoryStorage());
            await state.SaveAsync(new Session(ValidLogin, Profile));
            var scenario = new EvidenceScenario(state, onDisk
                ? Path.Combine(Path.GetTempPath(), $"MarcaSegura-evidence-{Guid.NewGuid():N}.db3")
                : ":memory:");
            try
            {
                await scenario.Store.AddAsync(Profile.Id, scenario.Request, scenario.Mark);
                return scenario;
            }
            catch
            {
                await scenario.DisposeAsync();
                throw;
            }
        }

        public Task<string> RunAsync() => sync.RunAsync();
        public ViewModels.HistoryModel History() => new(State, Store, sync, Client);
        public async Task<AttendanceRow> ReadAsync() => Assert.Single(await Store.ReadAsync(Profile.Id));

        public async Task RemoveNeverSentProofAsync()
        {
            var row = await ReadAsync();
            row.Summary = JsonSerializer.Serialize(row.Mark, ApiClient.Json);
            await connection.UpdateAsync(row);
        }

        public MarcacionDetalle Detail(int owner) => new(Mark.Id, owner, Mark.SitioId, Mark.Tipo,
            Mark.FechaHoraDispositivo, Mark.FechaHoraDispositivo.AddSeconds(1), Mark.Latitud, Mark.Longitud,
            Mark.PrecisionMetros, Mark.DistanciaSitioM, Mark.DentroGeocerca, Mark.LlegadaTarde,
            SyntheticSelfie, Mark.Observacion);

        public async Task AssertEvidenceAsync(EstadoSync state, string? reason)
        {
            var row = await ReadAsync();
            Assert.Equal(state, row.EstadoSync);
            Assert.Equal(reason, row.Error);
            Assert.Equal(Profile.Id, row.OwnerId);
            Assert.Equal(Mark.Id, row.MarkId);
            Assert.Equal(Mark, row.Mark);
            Assert.Equal(Payload, row.Payload);
            var stored = JsonSerializer.Deserialize<CrearMarcacionRequest>(row.Payload!, ApiClient.Json)!;
            Assert.Equal(Convert.FromBase64String(SyntheticSelfie), Convert.FromBase64String(stored.SelfieBase64));
        }

        public async Task ReopenAsync()
        {
            await connection.CloseAsync();
            connection = new SQLiteAsyncConnection(path);
            Store = new AttendanceStore(() => connection);
        }

        public async ValueTask DisposeAsync()
        {
            http.Dispose();
            await connection.CloseAsync();
            if (path != ":memory:")
                File.Delete(path);
        }
    }
}
