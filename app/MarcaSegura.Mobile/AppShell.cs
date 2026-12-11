using MarcaSegura.Mobile.Views;

namespace MarcaSegura.Mobile;

public sealed class AppShell : Shell
{
    public AppShell(IServiceProvider services)
    {
        FlyoutBehavior = FlyoutBehavior.Disabled;
        AddRoot("login", "MarcaSegura", () => services.GetRequiredService<LoginPage>());
        AddRoot("marcar", "Asistencia", () => services.GetRequiredService<HomePage>());
        AddRoot("supervisor", "Supervisión", () => services.GetRequiredService<SupervisorPage>());
        Routing.RegisterRoute("confirmar", typeof(ConfirmationPage));
        Routing.RegisterRoute("geocerca", typeof(GeofencePage));
        Routing.RegisterRoute("historial", typeof(HistoryPage));
        Routing.RegisterRoute("personas", typeof(PersonasPage));
        Routing.RegisterRoute("sitios", typeof(SitesPage));
        Routing.RegisterRoute("equipo", typeof(TeamPage));
        Routing.RegisterRoute("reporte", typeof(ReportPage));
    }

    private void AddRoot(string route, string title, Func<object> page)
    {
        Items.Add(new ShellContent { Route = route, Title = title, ContentTemplate = new DataTemplate(page) });
    }
}
