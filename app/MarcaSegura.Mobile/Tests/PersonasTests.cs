using MarcaSegura.Mobile.Services;
using SQLite;

namespace MarcaSegura.Mobile.Tests;

public sealed class PersonasTests : IAsyncLifetime
{
    private readonly string path = Path.Combine(Path.GetTempPath(), $"personas-{Guid.NewGuid():N}.db3");

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await new SQLiteAsyncConnection(path).CloseAsync();
        File.Delete(path);
    }

    [Fact]
    public async Task FotoYCoordenadasSeRecuperanAlReabrirLaBase()
    {
        var store = new PersonasStore(path);
        var photo = new byte[] { 255, 216, 1, 2, 255, 217 };
        var saved = await store.AddAsync(7, "  Ana Reyes  ", photo, 14.0818, -87.2068);
        await new SQLiteAsyncConnection(path).CloseAsync();

        var reopened = Assert.Single(await new PersonasStore(path).ReadAsync(7));
        Assert.True(saved.Id > 0);
        Assert.Equal(saved.Id, reopened.Id);
        Assert.Equal(7, reopened.OwnerId);
        Assert.Equal("Ana Reyes", reopened.Nombre);
        Assert.Equal(Convert.ToBase64String(photo), reopened.FotoBase64);
        Assert.Equal(photo, Convert.FromBase64String(reopened.FotoBase64));
        Assert.Equal(14.0818, reopened.Latitud);
        Assert.Equal(-87.2068, reopened.Longitud);
        Assert.Equal(saved.CreadoUtc.Ticks, reopened.CreadoUtc.Ticks);
    }

    [Fact]
    public async Task CadaCuentaSoloLeeSusRegistros()
    {
        var store = new PersonasStore(path);
        await store.AddAsync(7, "Ana Reyes", [1], 0, 0);
        await store.AddAsync(8, "Luis Mejía", [2], 90, -180);

        Assert.Equal("Ana Reyes", Assert.Single(await store.ReadAsync(7)).Nombre);
        Assert.Equal("Luis Mejía", Assert.Single(await store.ReadAsync(8)).Nombre);
        Assert.Empty(await store.ReadAsync(9));
    }

    [Theory]
    [InlineData("   ", true, 0d, 0d, "nombre completo")]
    [InlineData("Ana", false, 0d, 0d, "fotografía")]
    [InlineData("Ana", true, null, 0d, "ubicación válida")]
    [InlineData("Ana", true, 91d, 0d, "ubicación válida")]
    [InlineData("Ana", true, 0d, -181d, "ubicación válida")]
    [InlineData("Ana", true, double.NaN, 0d, "ubicación válida")]
    [InlineData("Ana", true, 0d, double.PositiveInfinity, "ubicación válida")]
    public async Task ValidaLosDatosAntesDeInsertar(string nombre, bool tieneFoto, double? latitud,
        double? longitud, string mensaje)
    {
        var store = new PersonasStore(path);
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            store.AddAsync(7, nombre, tieneFoto ? [1] : [], latitud, longitud));

        Assert.Contains(mensaje, failure.Message);
        Assert.Empty(await store.ReadAsync(7));
    }
}
