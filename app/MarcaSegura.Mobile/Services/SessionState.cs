using Asistencia.Application;
using System.Text.Json;

namespace MarcaSegura.Mobile.Services;

public sealed record Session(LoginResponse Login, PerfilResponse Profile);

public sealed class SessionState(ISecureStorage storage)
{
    private const string StorageKey = "marca-segura.session.v1";
    private readonly SemaphoreSlim gate = new(1);
    public Session? Current { get; private set; }
    public event Action? Ended;

    public async Task<Session?> ReadAsync()
    {
        var json = await storage.GetAsync(StorageKey);
        return json is null ? null : JsonSerializer.Deserialize<Session>(json, ApiClient.Json);
    }

    public async Task SaveAsync(Session session)
    {
        await gate.WaitAsync();
        try
        {
            await storage.SetAsync(StorageKey, JsonSerializer.Serialize(session, ApiClient.Json));
            Current = session;
        }
        finally { gate.Release(); }
    }

    public async Task EndAsync(string? token = null)
    {
        await gate.WaitAsync();
        try
        {
            if (token is not null)
            {
                var saved = Current ?? await ReadAsync();
                if (saved?.Login.Token != token)
                    return;
            }

            Current = null;
            storage.Remove(StorageKey);
        }
        finally { gate.Release(); }
        Ended?.Invoke();
    }
}
