using MarcaSegura.Mobile.ViewModels;

namespace MarcaSegura.Mobile.Views;

public partial class SupervisorPage : ContentPage
{
    public SupervisorPage(SupervisorModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}

public partial class SitesPage : ContentPage
{
    public SitesPage(SitesModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}

public partial class TeamPage : ContentPage
{
    public TeamPage(TeamModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}

public partial class ReportPage : ContentPage
{
    public ReportPage(ReportModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}
