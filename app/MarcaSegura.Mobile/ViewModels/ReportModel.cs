using Asistencia.Application;
using Asistencia.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;
using System.Text.Json;

namespace MarcaSegura.Mobile.ViewModels;

public sealed partial class ReportModel(SessionState session, ApiClient api) : SupervisorScreen(session)
{
    [ObservableProperty] private DateTime from = HoraHonduras.Local(DateTime.UtcNow).Date.AddDays(-6);
    [ObservableProperty] private DateTime through = HoraHonduras.Local(DateTime.UtcNow).Date;
    [ObservableProperty] private IReadOnlyList<ResumenEmpleado> results = [];
    [ObservableProperty] private bool empty;

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        Empty = false;
        if (From.Date > Through.Date)
            throw new InvalidOperationException("La fecha inicial debe ser anterior o igual a la final.");

        try
        {
            Results = await api.ReportAsync(Active.Login.Token, DateOnly.FromDateTime(From), DateOnly.FromDateTime(Through));
        }
        catch (JsonException)
        {
            Message = "La API devolvió el reporte en un formato que la aplicación no pudo leer.";
            return;
        }

        Empty = Results.Count == 0;
    });
}
