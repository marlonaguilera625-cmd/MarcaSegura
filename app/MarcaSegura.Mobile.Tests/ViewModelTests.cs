using Asistencia.Application;
using Asistencia.Domain;
using MarcaSegura.Mobile.Services;
using MarcaSegura.Mobile.ViewModels;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;

namespace MarcaSegura.Mobile.Tests;

public sealed partial class ViewModelTests
{
    private static readonly SitioResponse Site = new(7, "Edificio", "Centro", 15, -88,
        100, new TimeOnly(8, 0), new TimeOnly(17, 0), 5, true);
    private static readonly PerfilResponse Profile = new(2, "empleado", "Empleado", Rol.Empleado, Site);
    private static readonly LoginResponse ValidLogin = OfflineSessionTests.Login(Profile.Id, DateTimeOffset.UtcNow.AddHours(8));

    [Fact]
    public async Task LoginSendsCredentialsThenUsesBearerForProfile()
    {
        var state = new SessionState(new MemoryStorage());
        using var http = BuildHttp(state, async request =>
        {
            if (request.RequestUri?.AbsolutePath == "/api/auth/login")
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Null(request.Headers.Authorization);
                var data = await request.Content!.ReadFromJsonAsync<LoginRequest>();
                Assert.Equal(new LoginRequest("empleado", "prueba"), data);
                return Json(ValidLogin);
            }

            Assert.Equal("/api/auth/me", request.RequestUri?.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal(ValidLogin.Token, request.Headers.Authorization?.Parameter);
            return Json(Profile);
        });

        var navigation = new LoginNavigation();
        var model = new LoginModel(new ApiClient(http), state, navigation, new ConnectivityStub(NetworkAccess.Internet))
        {
            User = " empleado ",
            Password = "prueba"
        };
        await model.SignInCommand.ExecuteAsync(null);

        Assert.True(navigation.Opened);
        Assert.Equal("", model.Password);
        Assert.Equal(new Session(ValidLogin, Profile), await state.ReadAsync());
    }

    [Fact]
    public async Task ExpiredTokenOnProfileClearsStorage()
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin, Profile));
        using var http = BuildHttp(state, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        var ended = false;
        state.Ended += () => ended = true;

        var error = await Assert.ThrowsAsync<ApiException>(() => new ApiClient(http).ProfileAsync(ValidLogin.Token));

        Assert.Equal(HttpStatusCode.Unauthorized, error.Status);
        Assert.True(ended);
        Assert.Null(state.Current);
        Assert.Null(await state.ReadAsync());
    }

    [Fact]
    public async Task RestoreUsesCachedProfileWithoutInternet()
    {
        var saved = new Session(ValidLogin, Profile);
        var storage = new MemoryStorage();
        await new SessionState(storage).SaveAsync(saved);
        var secondLaunch = new SessionState(storage);
        using var http = BuildHttp(secondLaunch, _ => throw new InvalidOperationException("Sin red"));
        var navigation = new LoginNavigation();
        var model = new LoginModel(new ApiClient(http), secondLaunch, navigation, new ConnectivityStub(NetworkAccess.None));

        await model.RestoreCommand.ExecuteAsync(null);

        Assert.True(navigation.Opened);
        Assert.Equal(saved, secondLaunch.Current);
    }

    [Fact]
    public async Task HomeDisablesMarkingAndOffersSettingsWhenLocationIsDenied()
    {
        var model = await HomeAsync(_ => throw new PermissionException("La ubicación es necesaria para marcar."));

        await model.LocateCommand.ExecuteAsync(null);

        Assert.False(model.CanMark);
        Assert.True(model.NeedsSettings);
        Assert.Contains("ubicación", model.Message);
    }

    [Fact]
    public async Task HomeDisplaysDistanceAndAllowsOutOfZoneConfirmation()
    {
        var model = await HomeAsync(_ => new Position(new Location(15, -88), 15, 125, false));

        await model.LocateCommand.ExecuteAsync(null);

        Assert.True(model.CanMark);
        Assert.Contains("Fuera", model.Distance);
        Assert.Contains("125", model.Distance);
        Assert.False(model.IsBusy);
    }

    [Fact]
    public async Task QueueRetainsIdsAndDistinguishesDuplicateFromAlternationConflict()
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin, Profile));
        var database = new SQLite.SQLiteAsyncConnection(":memory:");
        try
        {
            var store = new AttendanceStore(() => database);
            var now = DateTime.UtcNow;
            var entry = new MarcaResumen(Guid.NewGuid(), Site.Id, TipoMarcacion.Entrada, now, default,
                15, -88, 20, 0, true, false, null);
            var exit = entry with { Id = Guid.NewGuid(), Tipo = TipoMarcacion.Salida };
            await AddAsync(entry, Profile.Id);
            await AddAsync(exit, Profile.Id);
            await AddAsync(entry with { Id = Guid.NewGuid() }, Profile.Id + 1);
            var detail = new MarcacionDetalle(entry.Id, Profile.Id, Site.Id, entry.Tipo, now, now,
                entry.Latitud, entry.Longitud, entry.PrecisionMetros, 0, true, false, "", null);
            var posts = new List<Guid?>();
            using var http = BuildHttp(state, async request =>
            {
                if (request.Method == HttpMethod.Post)
                {
                    var mark = await request.Content!.ReadFromJsonAsync<CrearMarcacionRequest>(ApiClient.Json);
                    posts.Add(mark!.Id);
                    return new HttpResponseMessage(HttpStatusCode.Conflict);
                }

                return request.RequestUri!.AbsolutePath switch
                {
                    "/api/marcaciones/mias" => Json(Array.Empty<HistorialDia>()),
                    var path when path.EndsWith(entry.Id.ToString()) => Json(detail),
                    _ => new HttpResponseMessage(HttpStatusCode.NotFound)
                };
            });
            var sync = new AttendanceSync(new ApiClient(http), store, state, new ConnectivityStub(NetworkAccess.Internet));
            (int Sent, int Rejected) outcome = default;
            sync.Completed += (sent, rejected) => outcome = (sent, rejected);

            await sync.RunAsync();

            Assert.Equal(new Guid?[] { entry.Id, exit.Id }, posts);
            Assert.Equal((1, 1), outcome);
            var rows = await store.ReadAsync(Profile.Id);
            Assert.Equal(EstadoSync.Sincronizado, rows.Single(row => row.MarkId == entry.Id).EstadoSync);
            Assert.Equal(EstadoSync.Rechazado, rows.Single(row => row.MarkId == exit.Id).EstadoSync);
            Assert.Equal(EstadoSync.PendienteCrear, Assert.Single(await store.ReadAsync(Profile.Id + 1)).EstadoSync);

            Task AddAsync(MarcaResumen mark, int owner) => store.AddAsync(owner, new CrearMarcacionRequest
            {
                Id = mark.Id, SitioId = mark.SitioId, Tipo = mark.Tipo, FechaHoraDispositivo = mark.FechaHoraDispositivo
            }, mark);
        }
        finally { await database.CloseAsync(); }
    }

    [Fact]
    public async Task SupervisorTeamUsesTheAppliedFiltersWhenPaging()
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin with { Rol = Rol.Supervisor },
            Profile with { Rol = Rol.Supervisor, SitioAsignado = null }));
        var queries = new List<string>();
        using var http = BuildHttp(state, request =>
        {
            var url = request.RequestUri!;
            if (url.AbsolutePath == "/api/sitios")
                return Task.FromResult(Json(new[] { Site }));
            Assert.Equal("/api/marcaciones", url.AbsolutePath);
            queries.Add(url.Query);
            return Task.FromResult(Json(new PaginaEquipo([], queries.Count, 20, 21)));
        });
        var model = new TeamModel(state, new ApiClient(http)) { Date = new DateTime(2026, 11, 16) };

        await model.LoadCommand.ExecuteAsync(null);
        model.Date = new DateTime(2026, 11, 20);
        await model.NextCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "?page=1&pageSize=20&fecha=2026-11-16", "?page=2&pageSize=20&fecha=2026-11-16" }, queries);
        Assert.True(model.CanGoBack);
        Assert.False(model.CanGoForward);
    }

    [Fact]
    public async Task SupervisorSitesLoadsDirectJsonAndRefreshesTheBoundList()
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin with { Rol = Rol.Supervisor },
            Profile with { Rol = Rol.Supervisor, SitioAsignado = null }));
        var requests = 0;
        using var http = BuildHttp(state, request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/sitios?incluirInactivos=true", request.RequestUri?.PathAndQuery);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal(ValidLogin.Token, request.Headers.Authorization?.Parameter);
            requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(requests == 1 ? """
                    [{"id":1,"nombre":"Sitio de prueba","direccion":"Centro","latitud":0,"longitud":0,
                      "radioMetros":100,"horaEntrada":"08:00:00","horaSalida":"17:00:00","toleranciaMin":5,"activo":true}]
                    """ : "[]", Encoding.UTF8, "application/json")
            });
        });
        var model = new SitesModel(state, new ApiClient(http));
        var changes = 0;
        model.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(SitesModel.Sites)) changes++; };

        await model.LoadCommand.ExecuteAsync(null);
        var site = Assert.Single(model.Sites);
        Assert.Equal("Sitio de prueba", site.Nombre);
        Assert.Equal(new TimeOnly(8, 0), site.HoraEntrada);
        Assert.True(site.Activo);
        Assert.False(model.Empty);

        await model.LoadCommand.ExecuteAsync(null);
        Assert.Empty(model.Sites);
        Assert.True(model.Empty);
        Assert.Equal(2, changes);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent)]
    [InlineData(HttpStatusCode.Conflict)]
    public async Task SupervisorSiteDeleteRequiresConfirmationAndHandlesServerResult(HttpStatusCode status)
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin with { Rol = Rol.Supervisor },
            Profile with { Rol = Rol.Supervisor, SitioAsignado = null }));
        var site = new SitioResponse(42, "Sitio de prueba", "Centro", 0, 0, 100,
            new TimeOnly(8, 0), new TimeOnly(17, 0), 0, false);
        var requests = 0;
        using var http = BuildHttp(state, request =>
        {
            Assert.Equal(HttpMethod.Delete, request.Method);
            Assert.Equal("/api/sitios/42", request.RequestUri?.AbsolutePath);
            Assert.Equal(ValidLogin.Token, request.Headers.Authorization?.Parameter);
            requests++;
            return Task.FromResult(new HttpResponseMessage(status));
        });
        var model = new SitesModel(state, new ApiClient(http)) { Sites = [site] };

        model.RequestDeleteCommand.Execute(site);
        Assert.Equal(site, model.SiteToDelete);
        model.CancelDeleteCommand.Execute(null);
        await model.ConfirmDeleteCommand.ExecuteAsync(null);
        Assert.Equal(0, requests);

        model.RequestDeleteCommand.Execute(site);
        await model.ConfirmDeleteCommand.ExecuteAsync(null);
        await model.ConfirmDeleteCommand.ExecuteAsync(null);
        Assert.Equal(1, requests);
        Assert.False(model.ConfirmingDelete);
        if (status == HttpStatusCode.NoContent)
        {
            Assert.Empty(model.Sites);
            Assert.True(model.Empty);
            Assert.Equal("Sitio eliminado.", model.Message);
        }
        else
        {
            Assert.Equal(site, Assert.Single(model.Sites));
            Assert.Contains("desactivarlo", model.Message);
        }
    }

    [Theory]
    [InlineData("json", "formato")]
    [InlineData("connection", "conectar")]
    [InlineData("forbidden", "permiso")]
    [InlineData("unauthorized", "sesión")]
    public async Task SupervisorSitesDistinguishesErrorsFromAnEmptyResult(string failure, string message)
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin with { Rol = Rol.Supervisor },
            Profile with { Rol = Rol.Supervisor, SitioAsignado = null }));
        var first = true;
        using var http = BuildHttp(state, _ =>
        {
            if (first)
            {
                first = false;
                return Task.FromResult(Json(Array.Empty<SitioResponse>()));
            }

            return Task.FromResult(failure switch
            {
                "json" => Json(new { sitios = Array.Empty<SitioResponse>() }),
                "connection" => throw new HttpRequestException(),
                "forbidden" => new HttpResponseMessage(HttpStatusCode.Forbidden),
                _ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
            });
        });
        var model = new SitesModel(state, new ApiClient(http));

        await model.LoadCommand.ExecuteAsync(null);
        Assert.True(model.Empty);

        await model.LoadCommand.ExecuteAsync(null);
        Assert.Contains(message, model.Message);
        Assert.False(model.Empty);
        Assert.False(model.IsBusy);
    }

    [Fact]
    public void SupervisorReportTemplateResolvesItsDtoFromThePageScope()
    {
        using var xaml = typeof(ViewModelTests).Assembly.GetManifestResourceStream("ReportPage.xaml")!;
        var page = XDocument.Load(xaml).Root!;
        XNamespace maui = page.Name.Namespace;
        XNamespace x = "http://schemas.microsoft.com/winfx/2009/xaml";
        var template = Assert.Single(page.Descendants(maui + "DataTemplate"));
        Assert.Equal("dto:ResumenEmpleado", (string?)template.Attribute(x + "DataType"));
        Assert.Equal("clr-namespace:Asistencia.Application;assembly=Asistencia.Application",
            page.GetNamespaceOfPrefix("dto")?.NamespaceName);

        var bindings = template.Descendants(maui + "Label").Select(label => (string?)label.Attribute("Text")).ToArray();
        Assert.Equal(4, bindings.Length);
        Assert.Contains("{Binding " + nameof(ResumenEmpleado.Empleado) + "}", bindings);
        Assert.Contains(bindings, binding => binding?.StartsWith("{Binding " + nameof(ResumenEmpleado.HorasTrabajadas) + ",") == true);
        Assert.Contains(bindings, binding => binding?.StartsWith("{Binding " + nameof(ResumenEmpleado.LlegadasTarde) + ",") == true);
        Assert.Contains(bindings, binding => binding?.StartsWith("{Binding " + nameof(ResumenEmpleado.FueraDeZona) + ",") == true);
    }

    [Fact]
    public async Task SupervisorReportPublishesTheDirectJsonResponseAndLoadingState()
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin with { Rol = Rol.Supervisor },
            Profile with { Rol = Rol.Supervisor, SitioAsignado = null }));
        var response = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var http = BuildHttp(state, request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/reportes/asistencia?desde=2026-11-20&hasta=2026-11-20", request.RequestUri?.PathAndQuery);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal(ValidLogin.Token, request.Headers.Authorization?.Parameter);
            return response.Task;
        });
        var day = new DateTime(2026, 11, 20);
        var model = new ReportModel(state, new ApiClient(http)) { From = day, Through = day };
        var changed = false;
        model.PropertyChanged += (_, args) => changed |= args.PropertyName == nameof(ReportModel.Results);

        var loading = model.LoadCommand.ExecuteAsync(null);
        Assert.True(model.IsBusy);
        response.SetResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                [{"empleadoId":27,"empleado":"Persona de fixture","horasTrabajadas":7.25,"llegadasTarde":2,"fueraDeZona":3}]
                """, Encoding.UTF8, "application/json")
        });
        await loading;

        Assert.Equal(new ResumenEmpleado(27, "Persona de fixture", 7.25, 2, 3), Assert.Single(model.Results));
        Assert.True(changed);
        Assert.False(model.IsBusy);
        Assert.False(model.Empty);
        Assert.Empty(model.Message);
    }

    [Theory]
    [InlineData("connection", "conectar")]
    [InlineData("json", "formato")]
    [InlineData("forbidden", "permiso")]
    public async Task SupervisorReportDistinguishesAnEmptyResponseFromAnError(string failure, string message)
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin with { Rol = Rol.Supervisor },
            Profile with { Rol = Rol.Supervisor, SitioAsignado = null }));
        var requests = 0;
        using var http = BuildHttp(state, _ => Task.FromResult(++requests == 1
            ? Json(Array.Empty<ResumenEmpleado>())
            : failure switch
            {
                "connection" => throw new HttpRequestException(),
                "json" => Json(new { empleados = Array.Empty<ResumenEmpleado>() }),
                _ => new HttpResponseMessage(HttpStatusCode.Forbidden)
            }));
        var model = new ReportModel(state, new ApiClient(http));

        await model.LoadCommand.ExecuteAsync(null);
        Assert.True(model.Empty);

        await model.LoadCommand.ExecuteAsync(null);
        Assert.Contains(message, model.Message);
        Assert.False(model.Empty);
        Assert.False(model.IsBusy);
    }

    private static async Task<HomeModel> HomeAsync(Func<SitioResponse, Position> locate)
    {
        var state = new SessionState(new MemoryStorage());
        await state.SaveAsync(new Session(ValidLogin, Profile));
        var api = new ApiClient(new HttpClient(new HttpStub(_ => throw new InvalidOperationException("Sin red"))));
        var store = new AttendanceStore();
        return new HomeModel(state, store, new AttendanceSync(api, store, state, new ConnectivityStub(NetworkAccess.None)),
            new CaptureStub(locate), new Navigation(state), new AttendanceNotifications());
    }

    private static HttpClient BuildHttp(SessionState session, Func<HttpRequestMessage, Task<HttpResponseMessage>> send) =>
        new(new AuthHandler(session) { InnerHandler = new HttpStub(send) }) { BaseAddress = new Uri("https://asistencia.test/") };

    private static HttpResponseMessage Json<T>(T value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };

    private sealed class HttpStub(Func<HttpRequestMessage, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request);
    }

    private sealed class LoginNavigation : ILoginNavigation
    {
        public bool Opened { get; private set; }
        public Task HomeAsync()
        {
            Opened = true;
            return Task.CompletedTask;
        }
    }

    private sealed class MemoryStorage : ISecureStorage
    {
        private readonly Dictionary<string, string> values = [];
        public Task<string?> GetAsync(string key) => Task.FromResult(values.GetValueOrDefault(key));
        public Task SetAsync(string key, string value)
        {
            values[key] = value;
            return Task.CompletedTask;
        }
        public bool Remove(string key) => values.Remove(key);
        public void RemoveAll() => values.Clear();
    }

    private sealed class ConnectivityStub(NetworkAccess access) : IConnectivity
    {
        public NetworkAccess NetworkAccess => access;
        public IEnumerable<ConnectionProfile> ConnectionProfiles => [];
        public event EventHandler<ConnectivityChangedEventArgs> ConnectivityChanged { add { } remove { } }
    }

    private sealed class CaptureStub(Func<SitioResponse, Position> locate) : IDeviceCapture
    {
        public Task<Position> LocateAsync(SitioResponse site, Action<string>? diagnostic = null) => Task.FromResult(locate(site));
        public Task<byte[]?> CaptureAsync() => Task.FromResult<byte[]?>(null);
    }
}
