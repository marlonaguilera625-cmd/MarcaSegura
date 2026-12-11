using Asistencia.Application;
using Asistencia.Domain;
using SQLite;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MarcaSegura.Mobile.Services;

public enum EstadoSync { Sincronizado, PendienteCrear, PendienteEditar, PendienteEliminar, Rechazado }

public sealed class AttendanceRow
{
    internal const string NeverSent = "neverSent";
    [PrimaryKey, AutoIncrement] public long Sequence { get; set; }
    [Indexed("IX_Attendance_Owner_Id", 1, Unique = true)] public int OwnerId { get; set; }
    [Indexed("IX_Attendance_Owner_Id", 2, Unique = true)] public Guid MarkId { get; set; }
    public EstadoSync EstadoSync { get; set; }
    public string Summary { get; set; } = "";
    public string? Payload { get; set; }
    public string? Error { get; set; }
    [Ignore] public MarcaResumen Mark => JsonSerializer.Deserialize<MarcaResumen>(Summary, ApiClient.Json)!;
    [Ignore] public bool CanEdit
    {
        get
        {
            if (EstadoSync != EstadoSync.PendienteCrear || Payload is null)
                return false;
            using var summary = JsonDocument.Parse(Summary);
            return summary.RootElement.TryGetProperty(NeverSent, out var value) && value.ValueKind == JsonValueKind.True;
        }
    }

    internal void SetSummary(MarcaResumen mark, bool neverSent)
    {
        var summary = JsonSerializer.SerializeToNode(mark, ApiClient.Json)!.AsObject();
        if (neverSent)
            summary[NeverSent] = true;
        Summary = summary.ToJsonString(ApiClient.Json);
    }
}

public sealed class SyncCursor
{
    [PrimaryKey] public int OwnerId { get; set; }
    public long ServerTicks { get; set; }
}

public sealed class AttendanceStore
{
    private readonly Lazy<Task<SQLiteAsyncConnection>> database;

    public AttendanceStore() : this(() => new SQLiteAsyncConnection(Path.Combine(
        FileSystem.AppDataDirectory, EnvironmentStorage.ForCurrentApi("asistencia.db3")))) { }

    internal AttendanceStore(Func<SQLiteAsyncConnection> connect) => database = new(() => OpenAsync(connect()));

    private static async Task<SQLiteAsyncConnection> OpenAsync(SQLiteAsyncConnection connection)
    {
        await connection.CreateTableAsync<AttendanceRow>();
        await connection.CreateTableAsync<SyncCursor>();
        return connection;
    }

    public async Task<List<AttendanceRow>> ReadAsync(int ownerId) =>
        await (await database.Value).Table<AttendanceRow>().Where(row => row.OwnerId == ownerId).ToListAsync();

    public async Task<TipoMarcacion> NextTypeAsync(int ownerId, DateTime utc)
    {
        var today = HoraHonduras.Local(utc).Date;
        var last = (await ReadAsync(ownerId))
            .Where(row => row.EstadoSync is EstadoSync.Sincronizado or EstadoSync.PendienteCrear)
            .Select(row => row.Mark).Where(mark => HoraHonduras.Local(mark.FechaHoraDispositivo).Date == today)
            .OrderBy(mark => mark.FechaHoraDispositivo).ThenBy(mark => mark.Id).LastOrDefault();
        return last?.Tipo == TipoMarcacion.Entrada ? TipoMarcacion.Salida : TipoMarcacion.Entrada;
    }

    public async Task AddAsync(int ownerId, CrearMarcacionRequest request, MarcaResumen summary,
        Func<bool>? isCurrent = null)
    {
        var row = new AttendanceRow
        {
            OwnerId = ownerId,
            MarkId = summary.Id,
            EstadoSync = EstadoSync.PendienteCrear,
            Payload = JsonSerializer.Serialize(request, ApiClient.Json)
        };
        row.SetSummary(summary, neverSent: true);
        await (await database.Value).RunInTransactionAsync(db =>
        {
            if (isCurrent is not null)
            {
                if (!isCurrent())
                    throw new InvalidOperationException("Tu sesión o sitio asignado cambió.");
                if (!CanAlternate(db, ownerId, summary, include: true))
                    throw new InvalidOperationException("Cambió la secuencia de la jornada. Vuelve a preparar la marcación.");
            }
            db.Insert(row);
        });
    }

    // The flag lives in the summary JSON. Legacy pending rows have no proof they were never sent.
    // Commit its removal before POST so a dropped response or process exit cannot restore editability.
    internal async Task<AttendanceRow?> AcquireAsync(int owner, Guid id, Func<bool> isCurrent)
    {
        AttendanceRow? acquired = null;
        await (await database.Value).RunInTransactionAsync(db =>
        {
            var row = Find(db, owner, id);
            if (!isCurrent() || row is not { EstadoSync: EstadoSync.PendienteCrear, Payload: not null })
                return;
            if (row.CanEdit)
            {
                row.SetSummary(row.Mark, neverSent: false);
                db.Update(row);
            }
            acquired = row;
        });
        return acquired;
    }

    internal Task EditObservationAsync(int owner, Guid id, string observation, Func<bool> isCurrent) =>
        ChangePendingAsync(owner, id, isCurrent, (db, row) =>
        {
            var mark = row.Mark;
            var value = ValidateObservation(observation, mark.DentroGeocerca);
            var payload = JsonNode.Parse(row.Payload!)!.AsObject();
            payload["observacion"] = value;
            row.Payload = payload.ToJsonString(ApiClient.Json);
            row.SetSummary(mark with { Observacion = value }, neverSent: true);
            db.Update(row);
        });

    internal static string? ValidateObservation(string observation, bool inside)
    {
        var value = observation.Trim();
        if (!inside && value.Length == 0)
            throw new InvalidOperationException("Estás fuera de la geocerca. Escribe una observación para continuar.");
        if (value.Length > 300)
            throw new InvalidOperationException("La observación admite hasta 300 caracteres.");
        return value.Length == 0 ? null : value;
    }

    internal Task DiscardAsync(int owner, Guid id, Func<bool> isCurrent) =>
        ChangePendingAsync(owner, id, isCurrent, (db, row) =>
        {
            if (!CanAlternate(db, owner, row.Mark, include: false))
                throw new InvalidOperationException("Descartar esta marcación rompería la secuencia de entradas y salidas.");
            db.Delete(row);
        });

    private async Task ChangePendingAsync(int owner, Guid id, Func<bool> isCurrent,
        Action<SQLiteConnection, AttendanceRow> change)
    {
        await (await database.Value).RunInTransactionAsync(db =>
        {
            if (!isCurrent())
                throw new InvalidOperationException("Tu sesión cambió. Vuelve a iniciar sesión.");
            var row = Find(db, owner, id);
            if (row is not { CanEdit: true })
                throw new InvalidOperationException("La marcación ya no está disponible para editar o descartar.");
            change(db, row);
        });
    }

    private static AttendanceRow? Find(SQLiteConnection db, int owner, Guid id) =>
        db.Table<AttendanceRow>().FirstOrDefault(row => row.OwnerId == owner && row.MarkId == id);

    private static bool CanAlternate(SQLiteConnection db, int owner, MarcaResumen mark, bool include)
    {
        var day = HoraHonduras.Local(mark.FechaHoraDispositivo).Date;
        var marks = db.Table<AttendanceRow>().Where(row => row.OwnerId == owner
            && (row.EstadoSync == EstadoSync.Sincronizado || row.EstadoSync == EstadoSync.PendienteCrear))
            .ToList().Where(row => row.MarkId != mark.Id).Select(row => row.Mark)
            .Where(item => HoraHonduras.Local(item.FechaHoraDispositivo).Date == day);
        if (include)
            marks = marks.Append(mark);
        TipoMarcacion? previous = null;
        foreach (var item in marks.OrderBy(item => item.FechaHoraDispositivo).ThenBy(item => item.Id))
        {
            if (!Marcacion.PuedeAlternar(item.Tipo, previous))
                return false;
            previous = item.Tipo;
        }
        return true;
    }

    public async Task<bool> RejectAsync(AttendanceRow row, string message, bool preservePayload = false)
    {
        var rejected = false;
        await (await database.Value).RunInTransactionAsync(db =>
        {
            var current = Find(db, row.OwnerId, row.MarkId);
            if (current is not { EstadoSync: EstadoSync.PendienteCrear } || current.Sequence != row.Sequence)
                return;
            current.EstadoSync = EstadoSync.Rechazado;
            current.Error = message;
            if (!preservePayload)
                current.Payload = null;
            rejected = db.Update(current) == 1;
        });
        return rejected;
    }

    public async Task<DateTime?> SinceAsync(int ownerId)
    {
        var cursor = await (await database.Value).FindAsync<SyncCursor>(ownerId);
        return cursor is null ? null : new DateTime(cursor.ServerTicks, DateTimeKind.Utc);
    }

    public async Task MergeAsync(int ownerId, IReadOnlyList<MarcaResumen> marks, bool advanceCursor)
    {
        if (marks.Count == 0)
            return;

        await (await database.Value).RunInTransactionAsync(db =>
        {
            foreach (var mark in marks)
            {
                var row = db.Table<AttendanceRow>().FirstOrDefault(item => item.OwnerId == ownerId && item.MarkId == mark.Id)
                    ?? new AttendanceRow { OwnerId = ownerId, MarkId = mark.Id };
                row.EstadoSync = EstadoSync.Sincronizado;
                row.Summary = JsonSerializer.Serialize(mark, ApiClient.Json);
                row.Payload = null;
                row.Error = null;
                if (row.Sequence == 0)
                    db.Insert(row);
                else
                    db.Update(row);
            }

            if (advanceCursor)
            {
                var current = db.Find<SyncCursor>(ownerId)?.ServerTicks ?? 0;
                var latest = marks.Max(mark => mark.FechaHoraServidor.Ticks);
                // Re-read a small overlap to include transactions that became visible out of order.
                db.InsertOrReplace(new SyncCursor { OwnerId = ownerId,
                    ServerTicks = Math.Max(current, latest - TimeSpan.TicksPerMinute) });
            }
        });
    }
}
