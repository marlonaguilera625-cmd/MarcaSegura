using MarcaSegura.Mobile.ViewModels;

namespace MarcaSegura.Mobile.Views;

public partial class LoginPage : ContentPage
{
    private readonly LoginModel model;
    private bool checkingApi;

    public LoginPage(LoginModel model)
    {
        InitializeComponent();
        this.model = model;
        BindingContext = model;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Dispatcher.Dispatch(async () =>
        {
            var connection = RefreshApiStatusAsync();
            if (model.RestoreCommand.CanExecute(null))
                await model.RestoreCommand.ExecuteAsync(null);
            await connection;
        });
    }

    private async void RefreshApiStatus(object? sender, EventArgs e) => await RefreshApiStatusAsync();

    private async Task RefreshApiStatusAsync()
    {
        if (checkingApi)
            return;

        checkingApi = true;
        RefreshStatusButton.IsEnabled = false;
        ApiStatus.Text = "Comprobando conexión con la API…";
        ApiStatusIcon.Source = "nc_status_wait.png";
        try
        {
            var available = await model.IsApiAvailableAsync();
            ApiStatus.Text = available ? "API disponible" : "API no disponible";
            ApiStatusIcon.Source = available ? "nc_status_ok.png" : "nc_status_down.png";
        }
        finally
        {
            RefreshStatusButton.IsEnabled = true;
            checkingApi = false;
        }
    }
}

public partial class HomePage : ContentPage
{
    public HomePage(HomeModel model)
    {
        InitializeComponent();
        BindingContext = model;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
        UpdateConnectivity(Connectivity.Current.NetworkAccess);
    }

    protected override void OnDisappearing()
    {
        Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
        base.OnDisappearing();
    }

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs args) =>
        Dispatcher.Dispatch(() => UpdateConnectivity(args.NetworkAccess));

    private void UpdateConnectivity(NetworkAccess access)
    {
        ConnectivityStatus.Text = access == NetworkAccess.Internet
            ? "Conexión a Internet disponible"
            : "Sin Internet · Las marcaciones se guardan en el dispositivo";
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
