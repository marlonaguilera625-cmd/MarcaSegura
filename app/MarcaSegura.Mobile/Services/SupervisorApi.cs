using Asistencia.Application;
using System.Globalization;

namespace MarcaSegura.Mobile.Services;

public sealed partial class ApiClient
{
    public Task<SitioResponse[]> SitesAsync(string token) =>
        SendAsync<SitioResponse[]>(HttpMethod.Get, "api/sitios?incluirInactivos=true", token);

    public Task<SitioResponse> CreateSiteAsync(string token, CrearSitioRequest site) =>
        SendAsync<SitioResponse>(HttpMethod.Post, "api/sitios", token, site);

    public Task<SitioResponse> UpdateSiteAsync(string token, int id, ActualizarSitioRequest site) =>
        SendAsync<SitioResponse>(HttpMethod.Put, $"api/sitios/{id}", token, site);

    public async Task DeleteSiteAsync(string token, int id)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"api/sitios/{id}", token);
    }

    public Task<PaginaEquipo> TeamAsync(string token, ConsultaEquipo filters)
    {
        var query = new List<string> { $"page={filters.Page}", $"pageSize={filters.PageSize}" };
        if (filters.SitioId is int site)
            query.Add($"sitioId={site}");
        if (filters.EmpleadoId is int employee)
            query.Add($"empleadoId={employee}");
        if (filters.Fecha is DateOnly date)
            query.Add($"fecha={DateParameter(date)}");
        return SendAsync<PaginaEquipo>(HttpMethod.Get, $"api/marcaciones?{string.Join("&", query)}", token);
    }

    public Task<ResumenEmpleado[]> ReportAsync(string token, DateOnly from, DateOnly through) =>
        SendAsync<ResumenEmpleado[]>(HttpMethod.Get,
            $"api/reportes/asistencia?desde={DateParameter(from)}&hasta={DateParameter(through)}", token);

    public Task<AsistenciaDiaria[]> DailyReportAsync(string token, DateOnly from, DateOnly through) =>
        SendAsync<AsistenciaDiaria[]>(HttpMethod.Get,
            $"api/reportes/asistencia/detalle?desde={DateParameter(from)}&hasta={DateParameter(through)}", token);

    private static string DateParameter(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
