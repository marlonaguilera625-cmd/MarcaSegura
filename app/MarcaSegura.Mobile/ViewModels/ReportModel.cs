using Asistencia.Application;
using Asistencia.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;
using System.Text.Json;

namespace MarcaSegura.Mobile.ViewModels;

public sealed partial class ReportModel(SessionState session, ApiClient api, IReportShare share) : SupervisorScreen(session)
{
    public ReportModel(SessionState session, ApiClient api) : this(session, api, new ReportShare()) { }

    [ObservableProperty] private DateTime from = HoraHonduras.Local(DateTime.UtcNow).Date.AddDays(-6);
    [ObservableProperty] private DateTime through = HoraHonduras.Local(DateTime.UtcNow).Date;
    [ObservableProperty] private IReadOnlyList<ResumenEmpleado> results = [];
    [ObservableProperty] private bool empty;
    private (DateOnly From, DateOnly Through, Session Owner)? loadedReport;

    public bool CanExport => loadedReport is { } report && Results.Count > 0 &&
        report.From == DateOnly.FromDateTime(From) && report.Through == DateOnly.FromDateTime(Through) &&
        ReferenceEquals(report.Owner, SessionState.Current);

    partial void OnFromChanged(DateTime value) => OnPropertyChanged(nameof(CanExport));
    partial void OnThroughChanged(DateTime value) => OnPropertyChanged(nameof(CanExport));

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        loadedReport = null;
        OnPropertyChanged(nameof(CanExport));
        Empty = false;
        if (From.Date > Through.Date)
            throw new InvalidOperationException("La fecha inicial debe ser anterior o igual a la final.");

        try
        {
            var requested = (DateOnly.FromDateTime(From), DateOnly.FromDateTime(Through), Active);
            var rows = await api.ReportAsync(requested.Item3.Login.Token, requested.Item1, requested.Item2);
            if (!ReferenceEquals(SessionState.Current, requested.Item3))
                return;
            Results = rows;
            loadedReport = requested;
            OnPropertyChanged(nameof(CanExport));
        }
        catch (JsonException)
        {
            Message = "La API devolvió el reporte en un formato que la aplicación no pudo leer.";
            return;
        }

        Empty = Results.Count == 0;
    });

    [RelayCommand]
    private Task ExportAsync() => RunAsync(async () =>
    {
        if (!CanExport || loadedReport is not { } report)
        {
            Message = "Consulta un reporte con los filtros actuales antes de exportar.";
            return;
        }

        var rows = await api.DailyReportAsync(report.Owner.Login.Token, report.From, report.Through);
        bool StillAuthorized() => CanExport && ReferenceEquals(SessionState.Current, report.Owner)
            && report.Owner.Login.Vencimiento > DateTimeOffset.UtcNow;
        if (!StillAuthorized())
            return;
        if (rows.Length == 0)
        {
            Message = "No hay marcaciones en el periodo consultado para exportar.";
            return;
        }

        var file = FormattableString.Invariant($"MarcaSegura-Asistencia-{report.From:yyyyMMdd}-{report.Through:yyyyMMdd}.csv");
        await share.ShareAsync(file, AttendanceCsv.Encode(rows), StillAuthorized);
    });
}
