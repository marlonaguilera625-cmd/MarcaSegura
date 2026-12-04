using MarcaSegura.Mobile.Services;
using MarcaSegura.Mobile.ViewModels;

namespace MarcaSegura.Mobile.Views;

public partial class PersonasPage : ContentPage
{
    private readonly PersonasModel model;
    private readonly SessionState session;

    public PersonasPage(PersonasModel model, SessionState session)
    {
        InitializeComponent();
        BindingContext = this.model = model;
        this.session = session;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        session.Ended += OnSessionEnded;
        model.LoadCommand.Execute(null);
    }

    protected override void OnDisappearing()
    {
        session.Ended -= OnSessionEnded;
        base.OnDisappearing();
    }

    private void OnSessionEnded() => Dispatcher.Dispatch(model.ClearSession);
}
