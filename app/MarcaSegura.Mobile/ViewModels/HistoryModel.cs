using Asistencia.Application;
using Asistencia.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.ViewModels;

public sealed record HistoryItem(AttendanceRow Row)
{
    public MarcaResumen Mark { get; } = Row.Mark;
    public string Title => $"{Mark.Tipo} · {HoraHonduras.Local(Mark.FechaHoraDispositivo):dd/MM/yyyy HH:mm}";
    public bool CanEdit => Row.CanEdit;
    public string Coordinates => $"{Mark.Latitud:F5}, {Mark.Longitud:F5} · precisión {Mark.PrecisionMetros:N0} m";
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
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial string SelectedType { get; set; } = "Todos";
    [ObservableProperty] public partial string SelectedStatus { get; set; } = "Todos";
    [ObservableProperty] public partial string ResultCount { get; set; } = "";
    [ObservableProperty] public partial HistoryItem? Selected { get; set; }
    [ObservableProperty] public partial bool HasSelection { get; set; }
    [ObservableProperty] public partial bool IsEditing { get; set; }
    [ObservableProperty] public partial string Observation { get; set; } = "";
    private IReadOnlyList<HistoryItem> items = [];
    private Session? loadedSession;
    private int offset;

    public string[] Types { get; } = ["Todos", "Entrada", "Salida"];
    public string[] Statuses { get; } = ["Todos", "Pendientes", "Sincronizadas", "Rechazadas"];

    partial void OnSearchChanged(string value) => ApplyFilters();
    partial void OnSelectedTypeChanged(string value) => ApplyFilters();
    partial void OnSelectedStatusChanged(string value) => ApplyFilters();
    partial void OnSelectedChanged(HistoryItem? value) => HasSelection = value is not null;

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        await ReadAsync();
        if (Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
        {
            Message = await sync.RunAsync();
            await ReadAsync();
        }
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
        var rows = active?.Profile.Rol == Rol.Empleado ? await store.ReadAsync(active.Profile.Id) : [];
        loadedSession = ReferenceEquals(active, session.Current) ? active : null;
        items = loadedSession is null ? [] : rows.Select(row => new HistoryItem(row)).ToArray();
        CloseDetail();
        ApplyFilters();
    }

    private void ApplyFilters()
    {
        var today = HoraHonduras.Local(DateTime.UtcNow).Date;
        var start = today.AddDays(-((int)today.DayOfWeek + 6) % 7 + offset * 7);
        var end = start.AddDays(7);
        Week = $"{start:dd/MM/yyyy} – {end.AddDays(-1):dd/MM/yyyy}";
        CanGoForward = offset < 0;
        var term = Search?.Trim() ?? "";
        Days = (ReferenceEquals(loadedSession, session.Current) ? items : [])
            .GroupBy(item => HoraHonduras.Local(item.Mark.FechaHoraDispositivo).Date)
            .Where(day => day.Key >= start && day.Key < end)
            .OrderByDescending(day => day.Key)
            .Select(day =>
            {
                var filtered = day.Where(item =>
                    (SelectedType is null or "Todos" || item.Mark.Tipo.ToString() == SelectedType)
                    && (SelectedStatus switch
                    {
                        "Pendientes" => item.Row.EstadoSync is EstadoSync.PendienteCrear or EstadoSync.PendienteEditar or EstadoSync.PendienteEliminar,
                        "Sincronizadas" => item.Row.EstadoSync == EstadoSync.Sincronizado,
                        "Rechazadas" => item.Row.EstadoSync == EstadoSync.Rechazado,
                        _ => true
                    })
                    && (item.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || (item.Mark.Observacion?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)
                        || item.Status.Contains(term, StringComparison.OrdinalIgnoreCase)))
                    .OrderBy(item => item.Mark.FechaHoraDispositivo).ThenBy(item => item.Mark.Id).ToArray();
                var hours = HistorialService.CalcularHoras(day.Where(item => item.Row.EstadoSync == EstadoSync.Sincronizado)
                    .Select(item => item.Mark));
                return new HistoryDay($"{day.Key:dd/MM/yyyy} · {hours:0.##} h trabajadas", filtered);
            })
            .Where(day => day.Items.Count > 0)
            .ToArray();
        IsEmpty = Days.Count == 0;
        ResultCount = $"Resultados: {Days.Sum(day => day.Items.Count)}";
    }

    [RelayCommand]
    private void ClearFilters()
    {
        offset = 0;
        Search = "";
        SelectedType = "Todos";
        SelectedStatus = "Todos";
        ApplyFilters();
    }

    [RelayCommand]
    private void OpenDetail(HistoryItem item)
    {
        if (!IsBusy && Owns(item))
            Selected = item;
    }

    [RelayCommand]
    private void CloseDetail()
    {
        Selected = null;
        Selfie = null;
        Observation = "";
        IsEditing = false;
    }

    private bool Owns(HistoryItem item) => loadedSession is { } active
        && ReferenceEquals(active, session.Current) && active.Profile.Id == item.Row.OwnerId;

    [RelayCommand]
    private void Edit()
    {
        if (Selected is { CanEdit: true } item && Owns(item))
        {
            Observation = item.Mark.Observacion ?? "";
            IsEditing = true;
        }
    }

    [RelayCommand]
    private Task SaveObservationAsync() => RunAsync(async () =>
    {
        if (Selected is not { } item || !Owns(item))
            return;
        await store.EditObservationAsync(item.Row.OwnerId, item.Mark.Id, Observation, () => Owns(item));
        await ReadAsync();
        Message = "Observación guardada.";
    });

    [RelayCommand]
    private Task DiscardAsync() => DiscardSelectedAsync(async () => Shell.Current?.CurrentPage is Page page
        && await page.DisplayAlertAsync("Descartar marcación",
            "¿Descartar esta marcación pendiente del teléfono?", "Descartar", "Cancelar"));

    internal Task DiscardSelectedAsync(Func<Task<bool>> confirm) => RunAsync(async () =>
    {
        if (Selected is not { CanEdit: true } item || !Owns(item) || !await confirm())
            return;
        await store.DiscardAsync(item.Row.OwnerId, item.Mark.Id, () => Owns(item));
        await ReadAsync();
        Message = "Marcación descartada.";
    });

    [RelayCommand]
    private Task MapAsync(HistoryItem item) => RunAsync(async () =>
    {
        if (Owns(item))
            await Map.Default.OpenAsync(item.Mark.Latitud, item.Mark.Longitud, new MapLaunchOptions { Name = item.Title });
    });

    [RelayCommand]
    private Task PhotoAsync(HistoryItem item) => RunAsync(async () =>
    {
        Selfie = null;
        if (!Owns(item) || session.Current is not { } active)
            return;
        var base64 = item.Row.EstadoSync switch
        {
            EstadoSync.Sincronizado => (await api.DetailAsync(active.Login.Token, item.Mark.Id)).SelfieBase64,
            _ when item.Row.Payload is { } payload => System.Text.Json.JsonSerializer
                .Deserialize<CrearMarcacionRequest>(payload, ApiClient.Json)?.SelfieBase64,
            _ => null
        };
        if (!Owns(item))
            return;
        if (base64 is null)
        {
            Message = "La selfie no está disponible.";
            return;
        }
        var bytes = Convert.FromBase64String(base64);
        Selfie = ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
    });
}
