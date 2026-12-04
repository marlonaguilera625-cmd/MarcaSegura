using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.ViewModels;

public abstract partial class ScreenModel : ObservableObject
{
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string message = "";
    [ObservableProperty] private bool needsSettings;
    [ObservableProperty] private string locationDiagnostic = "";
    public bool ShowLocationDiagnostic =>
#if DEBUG
        LocationDiagnostic.Length > 0;
#else
        false;
#endif

    partial void OnLocationDiagnosticChanged(string value) => OnPropertyChanged(nameof(ShowLocationDiagnostic));

    protected async Task RunAsync(Func<Task> work)
    {
        if (IsBusy)
            return;

        IsBusy = true;
        Message = "";
        NeedsSettings = false;
        try { await work(); }
        catch (PermissionException ex)
        {
            Message = ex.Message;
            NeedsSettings = true;
        }
        catch (Exception ex) { Message = Feedback.Message(ex); }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private static void Settings() => AppInfo.Current.ShowSettingsUI();
}
