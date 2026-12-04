using Asistencia.Application;
using Asistencia.Domain;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.ViewModels;

public sealed record TeamSite(int? Id, string Name);
public sealed record TeamMark(MarcaEquipo Item)
{
    public string Title => $"{Item.Empleado} · {Item.Marca.Tipo}";
    public string Summary => $"{Item.Sitio} · {HoraHonduras.Local(Item.Marca.FechaHoraDispositivo):dd/MM/yyyy HH:mm}";
    public string Zone => $"{Item.Marca.DistanciaSitioM} m · {(Item.Marca.DentroGeocerca ? "Dentro" : "Fuera")} de zona"
        + (Item.Marca.LlegadaTarde ? " · Llegada tarde" : "");
}

public sealed partial class TeamModel(SessionState session, ApiClient api) : SupervisorScreen(session)
{
    private int page = 1;
    private ConsultaEquipo? appliedFilters;

    [ObservableProperty] private IReadOnlyList<TeamSite> sites = [];
    [ObservableProperty] private TeamSite? selectedSite;
    [ObservableProperty] private DateTime date = HoraHonduras.Local(DateTime.UtcNow).Date;
    [ObservableProperty] private IReadOnlyList<TeamMark> marks = [];
    [ObservableProperty] private bool empty;
    [ObservableProperty] private bool canGoBack;
    [ObservableProperty] private bool canGoForward;
    [ObservableProperty] private string pageLabel = "";
    [ObservableProperty] private ImageSource? selfie;
    [ObservableProperty] private string selfieTitle = "";
    [ObservableProperty] private bool showSelfie;
    public bool ShowList => !ShowSelfie;

    partial void OnShowSelfieChanged(bool value) => OnPropertyChanged(nameof(ShowList));

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        if (Sites.Count == 0)
        {
            var sites = await api.SitesAsync(Active.Login.Token);
            Sites = [new(null, "Todos los sitios"), .. sites.Select(site => new TeamSite(site.Id, site.Nombre))];
            SelectedSite = Sites[0];
        }
        await QueryAsync(new ConsultaEquipo(SelectedSite?.Id, null, DateOnly.FromDateTime(Date)), 1);
    });

    [RelayCommand]
    private Task PreviousAsync() => RunAsync(() => QueryAsync(appliedFilters!, page - 1));

    [RelayCommand]
    private Task NextAsync() => RunAsync(() => QueryAsync(appliedFilters!, page + 1));

    private async Task QueryAsync(ConsultaEquipo filters, int targetPage)
    {
        var result = await api.TeamAsync(Active.Login.Token, filters with { Page = targetPage });
        appliedFilters = filters;
        page = result.Page;
        Marks = result.Items.Select(item => new TeamMark(item)).ToArray();
        Empty = Marks.Count == 0;
        CanGoBack = page > 1;
        CanGoForward = (long)page * result.PageSize < result.Total;
        PageLabel = $"Página {page} · {result.Total} marcaciones";
        ClosePhoto();
    }

    [RelayCommand]
    private Task PhotoAsync(TeamMark mark) => RunAsync(async () =>
    {
        ClosePhoto();
        var detail = await api.DetailAsync(Active.Login.Token, mark.Item.Marca.Id);
        var bytes = Convert.FromBase64String(detail.SelfieBase64);
        Selfie = ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
        SelfieTitle = mark.Title;
        ShowSelfie = true;
    });

    [RelayCommand]
    private void ClosePhoto()
    {
        ShowSelfie = false;
        Selfie = null;
    }

    [RelayCommand]
    private Task MapAsync(TeamMark mark) => RunAsync(async () =>
        await Map.Default.OpenAsync(mark.Item.Marca.Latitud, mark.Item.Marca.Longitud,
            new MapLaunchOptions { Name = mark.Title }));

    [RelayCommand]
    private Task ReportAsync() => RunAsync(() => Shell.Current.GoToAsync("reporte"));
}
