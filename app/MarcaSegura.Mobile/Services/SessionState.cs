using Asistencia.Application;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using System.Text;

namespace MarcaSegura.Mobile.Services;

public sealed record Session(LoginResponse Login, PerfilResponse Profile);
internal sealed record SessionEnvelope(string Payload, string Proof);
internal sealed record StoredSession(Session Value, string Raw, bool RequiresOnlineValidation);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Session))]
[JsonSerializable(typeof(SessionEnvelope))]
internal partial class SessionJson : JsonSerializerContext;

public sealed class SessionState(ISecureStorage storage)
{
    private static readonly string LegacyKey = EnvironmentStorage.ForCurrentApi("marca-segura.session.v1");
    private static readonly string StorageKey = EnvironmentStorage.ForCurrentApi("marca-segura.session.v2");
    private static readonly string ProofKey = EnvironmentStorage.ForCurrentApi("marca-segura.session.proof.v1");
    private readonly SemaphoreSlim gate = new(1);
    public Session? Current { get; private set; }
    public event Action? Ended;

    public async Task<Session?> ReadAsync() => (await ReadStoredAsync())?.Value;

    internal async Task<StoredSession?> ReadStoredAsync()
    {
        var json = await storage.GetAsync(StorageKey);
        if (json is null)
        {
            var legacy = await storage.GetAsync(LegacyKey);
            return legacy is null ? null : new(Deserialize(legacy), legacy, true);
        }

        var envelope = JsonSerializer.Deserialize(json, SessionJson.Default.SessionEnvelope);
        var proofKey = await storage.GetAsync(ProofKey);
        if (envelope is not { Payload: not null, Proof: not null } || proofKey is null ||
            !CryptographicOperations.FixedTimeEquals(
                Convert.FromBase64String(envelope.Proof), Sign(envelope.Payload, proofKey)))
            throw new CryptographicException("La sesión guardada no es íntegra.");

        return new(Deserialize(envelope.Payload), json, false);
    }

    public async Task SaveAsync(Session session)
    {
        await gate.WaitAsync();
        try
        {
            await WriteAsync(session);
        }
        finally { gate.Release(); }
    }

    internal async Task<bool> ActivateStoredAsync(StoredSession snapshot, PerfilResponse? validatedProfile)
    {
        await gate.WaitAsync();
        try
        {
            var key = snapshot.RequiresOnlineValidation ? LegacyKey : StorageKey;
            if (!string.Equals(await storage.GetAsync(key), snapshot.Raw, StringComparison.Ordinal) ||
                snapshot.RequiresOnlineValidation && (validatedProfile is null || await storage.GetAsync(StorageKey) is not null))
                return false;

            if (!CachedSessionToken.Matches(snapshot.Value with
                { Profile = validatedProfile ?? snapshot.Value.Profile }, DateTimeOffset.UtcNow))
                return false;

            if (validatedProfile is not null &&
                (snapshot.RequiresOnlineValidation || validatedProfile != snapshot.Value.Profile))
                await WriteAsync(snapshot.Value with { Profile = validatedProfile });
            else
                Current = snapshot.Value;
            return true;
        }
        finally { gate.Release(); }
    }

    private async Task WriteAsync(Session value)
    {
        var proofKey = await storage.GetAsync(ProofKey);
        if (proofKey is null)
        {
            proofKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            await storage.SetAsync(ProofKey, proofKey);
        }
        var payload = JsonSerializer.Serialize(value, SessionJson.Default.Session);
        var envelope = new SessionEnvelope(payload, Convert.ToBase64String(Sign(payload, proofKey)));
        await storage.SetAsync(StorageKey, JsonSerializer.Serialize(envelope, SessionJson.Default.SessionEnvelope));
        storage.Remove(LegacyKey);
        Current = value;
    }

    private static Session Deserialize(string json) =>
        JsonSerializer.Deserialize(json, SessionJson.Default.Session) is { Login: not null, Profile: not null } value
            ? value : throw new JsonException("La sesión guardada está incompleta.");

    private static byte[] Sign(string payload, string proofKey) =>
        HMACSHA256.HashData(Convert.FromBase64String(proofKey), Encoding.UTF8.GetBytes(payload));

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
            storage.Remove(LegacyKey);
            storage.Remove(StorageKey);
            storage.Remove(ProofKey);
        }
        finally { gate.Release(); }
        Ended?.Invoke();
    }
}
