using Asistencia.Application;
using Asistencia.Domain;
using MarcaSegura.Mobile.Services;
using MarcaSegura.Mobile.ViewModels;
using SQLite;
using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace MarcaSegura.Mobile.Tests;

public sealed class OfflineSessionTests
{
    private static readonly PerfilResponse Profile = new(2, "empleado", "Empleado", Rol.Empleado,
        new SitioResponse(7, "Sitio", "Centro", 15, -88, 100, new TimeOnly(8, 0), new TimeOnly(17, 0), 5, true));

    internal static LoginResponse Login(int id, DateTimeOffset expiry)
    {
        var exp = expiry.ToUnixTimeSeconds();
        var header = Base64Url.EncodeToString("""{"alg":"HS256"}"""u8);
        var body = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(new
        {
            sub = id.ToString(), role = "Empleado", nbf = exp - 28800, exp
        }));
        return new LoginResponse($"{header}.{body}.{Base64Url.EncodeToString(new byte[32])}", expiry, Rol.Empleado);
    }

    private static Session Valid() => new(Login(Profile.Id, DateTimeOffset.UtcNow.AddHours(2)), Profile);

    [Fact]
    public async Task ValidSessionSurvivesRestartOfflineWithoutWritingStorage()
    {
        var storage = new Storage();
        var session = Valid();
        await new SessionState(storage).SaveAsync(session);
        storage.ReadOnly = true;
        var result = await RestoreAsync(storage);
        Assert.Equal(session, result.State.Current);
        Assert.True(result.Opened);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("missing")]
    [InlineData("malformed")]
    [InlineData("tampered")]
    [InlineData("signed-out")]
    public async Task InvalidOrEndedSessionsStayAtLogin(string condition)
    {
        var storage = new Storage();
        var prior = new SessionState(storage);
        if (condition != "missing")
        {
            var session = Valid();
            await prior.SaveAsync(condition switch
            {
                "expired" => session with { Login = Login(Profile.Id, DateTimeOffset.UtcNow.AddMinutes(-1)) },
                "malformed" => session with { Login = session.Login with { Token = "not-a-jwt" } },
                _ => session
            });
            if (condition == "tampered")
            {
                var key = storage.Values.Keys.Single(key => key.EndsWith(".v2"));
                var envelope = JsonSerializer.Deserialize(storage.Values[key], SessionJson.Default.SessionEnvelope)!;
                var parts = session.Login.Token.Split('.');
                parts[2] = Base64Url.EncodeToString(Enumerable.Repeat((byte)1, 32).ToArray());
                storage.Values[key] = JsonSerializer.Serialize(
                    envelope with { Payload = envelope.Payload.Replace(session.Login.Token, string.Join(".", parts)) },
                    SessionJson.Default.SessionEnvelope);
            }
            if (condition == "signed-out")
                await prior.EndAsync();
        }

        var result = await RestoreAsync(storage);
        Assert.False(result.Opened);
        Assert.Null(result.State.Current);
        Assert.Null(await result.State.ReadAsync());
    }

    [Fact]
    public async Task TemporaryApiFailureKeepsProtectedSession()
    {
        var storage = new Storage();
        await new SessionState(storage).SaveAsync(Valid());
        var result = await RestoreAsync(storage, NetworkAccess.Internet,
            _ => throw new HttpRequestException("API de prueba no disponible"));
        Assert.True(result.Opened);
        Assert.Equal(Profile, result.State.Current?.Profile);
    }

    [Fact]
    public async Task LegacySessionRequiresOneSuccessfulProfileCheckAndThenWorksOffline()
    {
        var storage = new Storage();
        await storage.SetAsync("marca-segura.session.v1", JsonSerializer.Serialize(Valid(), ApiClient.Json));
        Assert.False((await RestoreAsync(storage)).Opened);
        var online = await RestoreAsync(storage, NetworkAccess.Internet, _ => Json(Profile));
        Assert.True(online.Opened);
        Assert.True((await RestoreAsync(storage)).Opened);
        Assert.Null(await storage.GetAsync("marca-segura.session.v1"));
    }

    [Fact]
    public async Task ApiUnauthorizedDoesNotRestoreAndClearsCache()
    {
        var storage = new Storage();
        await new SessionState(storage).SaveAsync(Valid());
        var result = await RestoreAsync(storage, NetworkAccess.Internet, _ => new HttpResponseMessage(HttpStatusCode.Unauthorized));
        Assert.False(result.Opened);
        Assert.Null(await result.State.ReadAsync());
    }

    [Fact]
    public async Task RestartPreservesPendingRowAndReconnectReconcilesItsOriginalIdOnce()
    {
        var storage = new Storage();
        await new SessionState(storage).SaveAsync(Valid());
        var path = Path.Combine(Path.GetTempPath(), $"marca-segura-restart-{Guid.NewGuid():N}.db3");
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var before = new SQLiteAsyncConnection(path);
        try
        {
            var first = new AttendanceStore(() => before);
            var mark = new MarcaResumen(id, 7, TipoMarcacion.Entrada, now, default, 15, -88, 10, 0, true, false, "Prueba");
            await first.AddAsync(Profile.Id, new CrearMarcacionRequest { Id = id, Observacion = "Prueba" }, mark);
            await before.CloseAsync();
            var restored = await RestoreAsync(storage);
            Assert.True(restored.Opened);
            var after = new SQLiteAsyncConnection(path);
            try
            {
                var store = new AttendanceStore(() => after);
                Assert.Equal(EstadoSync.PendienteCrear, Assert.Single(await store.ReadAsync(Profile.Id)).EstadoSync);
                var posts = 0;
                var detail = new MarcacionDetalle(id, Profile.Id, 7, TipoMarcacion.Entrada, now, now,
                    15, -88, 10, 0, true, false, "", "Prueba");
                using var http = Client(restored.State, request =>
                {
                    if (request.Method == HttpMethod.Post)
                    {
                        posts++;
                        var payload = JsonSerializer.Deserialize<CrearMarcacionRequest>(
                            request.Content!.ReadAsStringAsync().GetAwaiter().GetResult(), ApiClient.Json);
                        Assert.Equal(id, payload?.Id);
                        return new HttpResponseMessage(HttpStatusCode.Conflict);
                    }
                    return request.RequestUri!.AbsolutePath.EndsWith(id.ToString()) ? Json(detail) : Json(Array.Empty<HistorialDia>());
                });
                var sync = new AttendanceSync(new ApiClient(http), store, restored.State, new Network(NetworkAccess.Internet));
                await sync.RunAsync();
                await sync.RunAsync();
                var row = Assert.Single(await store.ReadAsync(Profile.Id));
                Assert.Equal(1, posts);
                Assert.Equal(id, row.MarkId);
                Assert.Equal("Prueba", row.Mark.Observacion);
                Assert.Equal(EstadoSync.Sincronizado, row.EstadoSync);
            }
            finally { await after.CloseAsync(); }
        }
        finally
        {
            await before.CloseAsync();
            File.Delete(path);
        }
    }

    private static async Task<(SessionState State, bool Opened)> RestoreAsync(Storage storage,
        NetworkAccess access = NetworkAccess.None, Func<HttpRequestMessage, HttpResponseMessage>? reply = null)
    {
        var state = new SessionState(storage);
        var navigation = new Landing();
        using var http = Client(state, reply ?? (_ => throw new Xunit.Sdk.XunitException("Solicitud inesperada")));
        var model = new LoginModel(new ApiClient(http), state, navigation, new Network(access));
        await model.RestoreCommand.ExecuteAsync(null);
        return (state, navigation.Opened);
    }

    private static HttpResponseMessage Json<T>(T value) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(value, options: ApiClient.Json) };

    private static HttpClient Client(SessionState state, Func<HttpRequestMessage, HttpResponseMessage> reply) =>
        new(new AuthHandler(state) { InnerHandler = new Transport(reply) }) { BaseAddress = new Uri("https://localhost") };

    private sealed class Transport(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(reply(request));
    }

    private sealed class Storage : ISecureStorage
    {
        internal Dictionary<string, string> Values { get; } = [];
        internal bool ReadOnly { get; set; }
        public Task<string?> GetAsync(string key) => Task.FromResult(Values.GetValueOrDefault(key));
        public Task SetAsync(string key, string value)
        {
            if (ReadOnly) throw new IOException("Escritura no disponible");
            Values[key] = value;
            return Task.CompletedTask;
        }
        public bool Remove(string key) => Values.Remove(key);
        public void RemoveAll() => Values.Clear();
    }

    private sealed class Landing : ILoginNavigation
    {
        internal bool Opened { get; private set; }
        public Task HomeAsync()
        {
            Opened = true;
            return Task.CompletedTask;
        }
    }

    private sealed class Network(NetworkAccess access) : IConnectivity
    {
        public NetworkAccess NetworkAccess => access;
        public IEnumerable<ConnectionProfile> ConnectionProfiles => [];
        public event EventHandler<ConnectivityChangedEventArgs>? ConnectivityChanged { add { } remove { } }
    }
}
