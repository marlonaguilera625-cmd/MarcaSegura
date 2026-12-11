using MarcaSegura.Mobile.Models;
using SQLite;

namespace MarcaSegura.Mobile.Services;

public sealed class PersonasStore
{
    private readonly Lazy<Task<SQLiteAsyncConnection>> database;

    public PersonasStore() : this(Path.Combine(FileSystem.AppDataDirectory, EnvironmentStorage.ForCurrentApi("personas.db3"))) { }

    internal PersonasStore(string path) => database = new(async () =>
    {
        var connection = new SQLiteAsyncConnection(path);
        await connection.CreateTableAsync<PersonaLocal>();
        return connection;
    });

    public async Task<PersonaLocal> AddAsync(int ownerId, string? nombre, byte[]? foto, double? latitud, double? longitud)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new InvalidOperationException("Escribe el nombre completo.");
        if (foto is not { Length: > 0 })
            throw new InvalidOperationException("Toma o selecciona una fotografía.");
        if (latitud is not double lat || longitud is not double lon || !PersonaLocal.CoordenadasValidas(lat, lon))
            throw new InvalidOperationException("Obtén una ubicación válida antes de guardar.");

        var persona = new PersonaLocal
        {
            OwnerId = ownerId,
            Nombre = nombre.Trim(),
            FotoBase64 = Convert.ToBase64String(foto),
            Latitud = lat,
            Longitud = lon,
            CreadoUtc = DateTime.UtcNow
        };
        await (await database.Value).InsertAsync(persona);
        return persona;
    }

    public async Task<List<PersonaLocal>> ReadAsync(int ownerId) =>
        await (await database.Value).Table<PersonaLocal>()
            .Where(persona => persona.OwnerId == ownerId).OrderByDescending(persona => persona.Id).ToListAsync();
}
