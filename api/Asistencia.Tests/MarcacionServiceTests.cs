using Asistencia.Application;
using Asistencia.Domain;

namespace Asistencia.Tests;

public sealed class MarcacionServiceTests
{
    private static readonly DateTime Ahora = new(2026, 11, 20, 14, 11, 0, DateTimeKind.Utc);
    private const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aP1sAAAAASUVORK5CYII=";

    [Fact]
    public async Task RegistraConElEmpleadoAutenticadoYCalculaLosDatosEnElServidor()
    {
        var repositorio = new Repositorio();
        var (estado, marca) = await Servicio(repositorio).CrearAsync(7, Solicitud(), default);

        Assert.Equal(RegistroMarcacion.Creada, estado);
        Assert.NotNull(marca);
        Assert.Equal(7, marca.EmpleadoId);
        Assert.Equal(Ahora, marca.FechaHoraServidor);
        Assert.Equal(0, marca.DistanciaSitioM);
        Assert.True(marca.DentroGeocerca);
        Assert.True(marca.LlegadaTarde);
    }

    [Fact]
    public async Task ReintentoDuplicadoSeReconoceAunqueYaExcedaLaVentana()
    {
        var servicio = Servicio(new Repositorio { Existe = true });
        var (estado, marca) = await servicio.CrearAsync(7,
            Solicitud() with { FechaHoraDispositivo = Ahora.AddHours(-13) }, default);

        Assert.Equal(RegistroMarcacion.Duplicada, estado);
        Assert.Null(marca);
    }

    [Theory]
    [InlineData("simulada")]
    [InlineData("base64")]
    [InlineData("firma")]
    [InlineData("sitio")]
    [InlineData("fuera")]
    [InlineData("antigua")]
    [InlineData("futura")]
    public async Task RechazaDatosInvalidosAntesDeGuardar(string caso)
    {
        var repositorio = new Repositorio();
        var request = Solicitud();
        request = caso switch
        {
            "simulada" => request with { IsFromMockProvider = true },
            "base64" => request with { SelfieBase64 = "%%%" },
            "firma" => request with { SelfieBase64 = "QUJD" },
            "sitio" => request with { SitioId = 2 },
            "fuera" => request with { Latitud = 16 },
            "antigua" => request with { FechaHoraDispositivo = Ahora.AddHours(-12).AddTicks(-1) },
            "futura" => request with { FechaHoraDispositivo = Ahora.AddMinutes(5).AddTicks(1) },
            _ => throw new ArgumentOutOfRangeException(nameof(caso))
        };

        await Assert.ThrowsAsync<ArgumentException>(() => Servicio(repositorio).CrearAsync(7, request, default));
        Assert.Null(repositorio.Guardada);
    }

    [Fact]
    public async Task AplicaElLimiteAlTamanoDecodificado()
    {
        var servicio = Servicio(new Repositorio());
        var bytes = new byte[MarcacionService.MaximoFotoBytes + 1];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        var request = Solicitud() with { SelfieBase64 = Convert.ToBase64String(bytes.AsSpan(0, bytes.Length - 1)) };

        var (estado, _) = await servicio.CrearAsync(7, request, default);
        Assert.Equal(RegistroMarcacion.Creada, estado);
        await Assert.ThrowsAsync<FotoDemasiadoGrandeException>(() => servicio.CrearAsync(7,
            request with { SelfieBase64 = Convert.ToBase64String(bytes) }, default));
    }

    private static CrearMarcacionRequest Solicitud() => new()
    {
        Id = Guid.NewGuid(), SitioId = 1, Tipo = TipoMarcacion.Entrada, FechaHoraDispositivo = Ahora,
        Latitud = 15, Longitud = -88, PrecisionMetros = 100, SelfieBase64 = Png
    };

    private static MarcacionService Servicio(Repositorio repositorio) => new(repositorio, repositorio, new Reloj());

    private sealed class Reloj : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(Ahora);
    }

    private sealed class Repositorio : IUsuarioRepository, IMarcacionRepository
    {
        public bool Existe { get; init; }
        public Marcacion? Guardada { get; private set; }

        public Task<Usuario?> BuscarPorIdAsync(int id, CancellationToken ct)
        {
            var sitio = new Sitio("Sitio", "Dirección", 15, -88, 100, new(8, 0), new(17, 0), 10);
            typeof(Sitio).GetProperty(nameof(Sitio.Id))!.SetValue(sitio, 1);
            var empleado = new Usuario("empleado", "Empleado", "hash", Rol.Empleado, sitio.Id);
            typeof(Usuario).GetProperty(nameof(Usuario.Id))!.SetValue(empleado, id);
            typeof(Usuario).GetProperty(nameof(Usuario.SitioAsignado))!.SetValue(empleado, sitio);
            return Task.FromResult<Usuario?>(empleado);
        }

        public Task<bool> ExisteAsync(Guid id, CancellationToken ct) => Task.FromResult(Existe);

        public Task<RegistroMarcacion> CrearAsync(Marcacion marca, CancellationToken ct)
        {
            Guardada = marca;
            return Task.FromResult(RegistroMarcacion.Creada);
        }

        public Task<Usuario?> BuscarPorNombreAsync(string nombreUsuario, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<Marcacion?> BuscarAsync(Guid id, int? empleadoId, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<MarcaResumen>> ListarAsync(int empleadoId, RangoHistorial rango, CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
