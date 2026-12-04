using Asistencia.Application;
using Asistencia.Domain;
using SQLite;
using System.Text.Json;

namespace MarcaSegura.Mobile.Services;

public enum EstadoSync { Sincronizado, PendienteCrear, PendienteEditar, PendienteEliminar, Rechazado }

public sealed class AttendanceRow
{
    [PrimaryKey, AutoIncrement] public long Sequence { get; set; }
    [Indexed("IX_Attendance_Owner_Id", 1, Unique = true)] public int OwnerId { get; set; }
    [Indexed("IX_Attendance_Owner_Id", 2, Unique = true)] public Guid MarkId { get; set; }
    public EstadoSync EstadoSync { get; set; }
    public string Summary { get; set; } = "";
    public string? Payload { get; set; }
    public string? Error { get; set; }
    [Ignore] public MarcaResumen Mark => JsonSerializer.Deserialize<MarcaResumen>(Summary, ApiClient.Json)!;
}

public sealed class SyncCursor
{
    [PrimaryKey] public int OwnerId { get; set; }
    public long ServerTicks { get; set; }
}

public sealed class AttendanceStore
{
    private readonly Lazy<Task<SQLiteAsyncConnection>> database;

    public AttendanceStore() : this(() => new SQLiteAsyncConnection(Path.Combine(FileSystem.AppDataDirectory, "asistencia.db3"))) { }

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

    public async Task AddAsync(int ownerId, CrearMarcacionRequest request, MarcaResumen summary)
    {
        await (await database.Value).InsertAsync(new AttendanceRow
        {
            OwnerId = ownerId,
            MarkId = summary.Id,
            EstadoSync = EstadoSync.PendienteCrear,
            Summary = JsonSerializer.Serialize(summary, ApiClient.Json),
            Payload = JsonSerializer.Serialize(request, ApiClient.Json)
        });
    }

    public async Task RejectAsync(AttendanceRow row, string message)
    {
        row.EstadoSync = EstadoSync.Rechazado;
        row.Error = message;
        row.Payload = null;
        await (await database.Value).UpdateAsync(row);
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
