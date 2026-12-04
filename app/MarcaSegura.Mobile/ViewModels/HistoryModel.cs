using Asistencia.Application;
using Asistencia.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.ViewModels;

public sealed record HistoryItem(AttendanceRow Row)
{
    public MarcaResumen Mark { get; } = Row.Mark;
    public string Title => $"{Mark.Tipo} · {HoraHonduras.Local(Mark.FechaHoraDispositivo):HH:mm}";
    public string Status => string.Join(" · ", new[]
    {
        Mark.LlegadaTarde ? "Llegada tarde" : null,
        Mark.DentroGeocerca ? "Dentro de zona" : "Fuera de zona",
        Row.EstadoSync switch
        {
            EstadoSync.Sincronizado => "Sincronizada",
            EstadoSync.Rechazado => $"Rechazada: {Row.Error}",
            _ => "Pendiente de sincronizar"
        }
    }.Where(value => value is not null));
}

public sealed record HistoryDay(string Title, IReadOnlyList<HistoryItem> Items);

public sealed partial class HistoryModel(SessionState session, AttendanceStore store, AttendanceSync sync, ApiClient api) : ScreenModel
{
    [ObservableProperty] private IReadOnlyList<HistoryDay> days = [];
    [ObservableProperty] private string week = "";
    [ObservableProperty] private bool isEmpty;
    [ObservableProperty] private bool canGoForward;
    [ObservableProperty] private ImageSource? selfie;
    private int offset;

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
            Message = await sync.RunAsync();
        await ReadAsync();
    });

    [RelayCommand]
    private Task PreviousAsync() => RunAsync(async () => { offset--; await ReadAsync(); });

    public Task RefreshAfterSyncAsync(string result) => RunAsync(async () =>
    {
        Message = result;
        await ReadAsync();
    });

    [RelayCommand]
    private Task NextAsync() => RunAsync(async () =>
    {
        if (offset < 0)
            offset++;
        await ReadAsync();
    });

    private async Task ReadAsync()
    {
        var active = session.Current;
        if (active is null)
            return;

        var today = HoraHonduras.Local(DateTime.UtcNow).Date;
        var start = today.AddDays(-((int)today.DayOfWeek + 6) % 7 + offset * 7);
        var end = start.AddDays(7);
        Week = $"{start:dd/MM/yyyy} – {end.AddDays(-1):dd/MM/yyyy}";
        CanGoForward = offset < 0;
        Selfie = null;
        Days = (await store.ReadAsync(active.Profile.Id)).Select(row => new HistoryItem(row))
            .GroupBy(item => HoraHonduras.Local(item.Mark.FechaHoraDispositivo).Date)
            .Where(day => day.Key >= start && day.Key < end)
            .OrderByDescending(day => day.Key)
            .Select(day => new HistoryDay(
                $"{day.Key:dd/MM/yyyy} · {HistorialService.CalcularHoras(day.Where(item => item.Row.EstadoSync == EstadoSync.Sincronizado).Select(item => item.Mark)):0.##} h trabajadas",
                day.OrderBy(item => item.Mark.FechaHoraDispositivo).ThenBy(item => item.Mark.Id).ToArray()))
            .ToArray();
        IsEmpty = Days.Count == 0;
    }

    [RelayCommand]
    private Task MapAsync(HistoryItem item) => RunAsync(async () =>
        await Map.Default.OpenAsync(item.Mark.Latitud, item.Mark.Longitud, new MapLaunchOptions { Name = item.Title }));

    [RelayCommand]
    private Task PhotoAsync(HistoryItem item) => RunAsync(async () =>
    {
        Selfie = null;
        if (session.Current is not { } active)
            return;
        var base64 = item.Row.EstadoSync switch
        {
            EstadoSync.Sincronizado => (await api.DetailAsync(active.Login.Token, item.Mark.Id)).SelfieBase64,
            EstadoSync.PendienteCrear => System.Text.Json.JsonSerializer
                .Deserialize<CrearMarcacionRequest>(item.Row.Payload!, ApiClient.Json)?.SelfieBase64,
            _ => null
        };
        if (base64 is null)
        {
            Message = "La selfie no está disponible.";
            return;
        }
        var bytes = Convert.FromBase64String(base64);
        Selfie = ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
    });
}
