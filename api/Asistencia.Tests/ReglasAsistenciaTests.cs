using Asistencia.Application;
using Asistencia.Domain;

namespace Asistencia.Tests;

public sealed class ReglasAsistenciaTests
{
    private static readonly Sitio Sitio = new("Sitio de prueba", "Dirección de prueba", 15.5, -88, 100,
        new TimeOnly(8, 0), new TimeOnly(17, 0), 10);
    private static readonly Usuario Empleado = new("empleado", "Empleado", "hash", Rol.Empleado, 1);

    [Theory]
    [InlineData(TipoMarcacion.Entrada, 10, false)]
    [InlineData(TipoMarcacion.Entrada, 11, true)]
    [InlineData(TipoMarcacion.Salida, 11, false)]
    public void LlegadaTardeSoloDespuesDeLaTolerancia(TipoMarcacion tipo, int minuto, bool esperada) =>
        Assert.Equal(esperada, Marcacion.EsLlegadaTarde(tipo, new DateTime(2026, 11, 20, 8, minuto, 0), Sitio));

    [Theory]
    [InlineData(TipoMarcacion.Entrada, null, true)]
    [InlineData(TipoMarcacion.Entrada, TipoMarcacion.Entrada, false)]
    [InlineData(TipoMarcacion.Entrada, TipoMarcacion.Salida, true)]
    [InlineData(TipoMarcacion.Salida, null, false)]
    [InlineData(TipoMarcacion.Salida, TipoMarcacion.Entrada, true)]
    [InlineData(TipoMarcacion.Salida, TipoMarcacion.Salida, false)]
    public void LasMarcasDeUnaJornadaSeAlternan(TipoMarcacion tipo, TipoMarcacion? previa, bool permitida) =>
        Assert.Equal(permitida, Marcacion.PuedeAlternar(tipo, previa));

    [Fact]
    public void UnSitioRechazaSalidaIgualAEntrada() =>
        Assert.Throws<ArgumentException>(() =>
            new Sitio("Prueba", "Dirección", 15, -88, 50, new TimeOnly(8, 0), new TimeOnly(8, 0), 0));

    [Fact]
    public void LaGeocercaExigeObservacionFueraDelRadio()
    {
        var sitio = new Sitio("Prueba", "Dirección", 15.5, -88, 100, new TimeOnly(8, 0), new TimeOnly(17, 0), 0);
        // La clave se asigna por SQL Server al persistir; el fixture simula el sitio ya registrado.
        typeof(Sitio).GetProperty(nameof(Sitio.Id))!.SetValue(sitio, 1);
        var ahora = new DateTime(2026, 11, 20, 14, 0, 0, DateTimeKind.Utc);

        Marcacion Crear(double latitud, string? observacion) =>
            new(Guid.NewGuid(), Empleado, sitio, TipoMarcacion.Entrada, ahora, ahora, latitud, -88, 25, "foto", observacion);

        Assert.True(Crear(15.5, null).DentroGeocerca);
        Assert.Throws<ArgumentException>(() => Crear(15.51, " "));
        Assert.False(Crear(15.51, "Acceso exterior").DentroGeocerca);
    }

    [Fact]
    public void ElHistorialSumaParesCompletosYOmiteEntradasSinSalida()
    {
        var marcas = new[] { Marca(TipoMarcacion.Entrada, 20), Marca(TipoMarcacion.Salida, 19),
            Marca(TipoMarcacion.Entrada, 17), Marca(TipoMarcacion.Salida, 16), Marca(TipoMarcacion.Entrada, 14) };

        Assert.Equal(4d, HistorialService.CalcularHoras(marcas));
    }

    [Fact]
    public void ElRangoUsaDiasLocalesEInstantesUtcDeRecepcion()
    {
        var rango = RangoHistorial.Interpretar("2026-11-20", "2026-11-20");
        Assert.Equal(new DateTime(2026, 11, 20, 6, 0, 0, DateTimeKind.Utc), rango.DispositivoDesde);
        Assert.Equal(new DateTime(2026, 11, 21, 6, 0, 0, DateTimeKind.Utc), rango.DispositivoHastaExclusivo);
        Assert.Equal(rango.DispositivoDesde,
            RangoHistorial.Interpretar("2026-11-20T06:00:00Z", null).ServidorDesde);
        Assert.Throws<ArgumentException>(() => RangoHistorial.Interpretar("2026-11-21", "2026-11-20"));
    }

    private static MarcaResumen Marca(TipoMarcacion tipo, int hora)
    {
        var fecha = new DateTime(2026, 11, 20, hora, 0, 0, DateTimeKind.Utc);
        return new(Guid.NewGuid(), 1, tipo, fecha, fecha, 15, -88, 20, 0, true, false, null);
    }
}
