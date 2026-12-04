using MarcaSegura.Mobile.ViewModels;
using System.Windows.Input;

namespace MarcaSegura.Mobile.Views;

public sealed class ScreenLifecycle : Behavior<ContentPage>
{
    public static readonly BindableProperty LoadProperty = BindableProperty.CreateAttached(
        "Load", typeof(ICommand), typeof(ScreenLifecycle), null);

    public static ICommand? GetLoad(BindableObject view) => (ICommand?)view.GetValue(LoadProperty);
    public static void SetLoad(BindableObject view, ICommand value) => view.SetValue(LoadProperty, value);

    private IDispatcherTimer? timer;

    protected override void OnAttachedTo(ContentPage page)
    {
        page.Appearing += OnAppearing;
        page.Disappearing += OnDisappearing;
    }

    protected override void OnDetachingFrom(ContentPage page)
    {
        page.Appearing -= OnAppearing;
        page.Disappearing -= OnDisappearing;
        timer?.Stop();
        timer = null;
    }

    private void OnAppearing(object? sender, EventArgs args)
    {
        var page = (ContentPage)sender!;
        if (page.BindingContext is HomeModel model)
        {
            model.UpdateClock();
            timer ??= page.Dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick -= OnTick;
            timer.Tick += OnTick;
            timer.Start();

            void OnTick(object? sender, EventArgs args) => model.UpdateClock();
        }

        if (GetLoad(page) is { } command && command.CanExecute(null))
            command.Execute(null);
    }

    private void OnDisappearing(object? sender, EventArgs args)
    {
        timer?.Stop();
        timer = null;
    }
}
