using MarcaSegura.Mobile.ViewModels;

namespace MarcaSegura.Mobile.Views;

public partial class LoginPage : ContentPage
{
    public LoginPage(LoginModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}

public partial class HomePage : ContentPage
{
    public HomePage(HomeModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}

public partial class ConfirmationPage : ContentPage
{
    public ConfirmationPage(ConfirmationModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}

public partial class HistoryPage : ContentPage
{
    public HistoryPage(HistoryModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }
}
