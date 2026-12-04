using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarcaSegura.Mobile.Models;
using MarcaSegura.Mobile.Services;

namespace MarcaSegura.Mobile.ViewModels;

public sealed record PersonaItem(PersonaLocal Record)
{
    public string Nombre => Record.Nombre;
    public string Coordenadas => FormattableString.Invariant($"{Record.Latitud:F6}, {Record.Longitud:F6}");
    public ImageSource Foto => ImageSource.FromStream(
        () => new MemoryStream(Convert.FromBase64String(Record.FotoBase64), writable: false));
}

public sealed partial class PersonasModel(SessionState session, PersonasStore store, PersonaDeviceCapture device) : ScreenModel
{
    private Session? loadedSession;
    private byte[]? photo;
    private Location? point;

    [ObservableProperty] public partial string Nombre { get; set; } = "";
    [ObservableProperty] public partial ImageSource? Preview { get; set; }
    [ObservableProperty] public partial string Latitud { get; set; } = "—";
    [ObservableProperty] public partial string Longitud { get; set; } = "—";
    [ObservableProperty] public partial PersonaItem[] Personas { get; set; } = [];
    [ObservableProperty] public partial string Confirmation { get; set; } = "";

    public bool HasPhoto => Preview is not null;
    public bool IsEmpty => Personas.Length == 0;
    public string CountText => Personas.Length == 1 ? "1 persona registrada" : $"{Personas.Length} personas registradas";
    public bool IsReady => !IsBusy;
    public bool HasConfirmation => Confirmation.Length > 0;

    partial void OnPreviewChanged(ImageSource? value) => OnPropertyChanged(nameof(HasPhoto));
    partial void OnConfirmationChanged(string value) => OnPropertyChanged(nameof(HasConfirmation));
    partial void OnPersonasChanged(PersonaItem[] value)
    {
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
    }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsBusy))
            OnPropertyChanged(nameof(IsReady));
    }

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        if (!ReferenceEquals(loadedSession, session.Current))
            ClearSession();
        var active = RequireSession();
        loadedSession = active;
        var rows = await store.ReadAsync(active.Profile.Id);
        CheckSession(active);
        Personas = rows.Select(row => new PersonaItem(row)).ToArray();
    });

    internal void ClearSession()
    {
        loadedSession = null;
        Personas = [];
        Confirmation = "";
        ClearForm();
    }

    [RelayCommand]
    private Task TakeAsync() => SetPhotoAsync(device.TakeAsync);

    [RelayCommand]
    private Task PickAsync() => SetPhotoAsync(device.PickAsync);

    private Task SetPhotoAsync(Func<Task<byte[]?>> read) => RunAsync(async () =>
    {
        var active = RequireSession();
        Confirmation = "";
        var bytes = await read();
        CheckSession(active);
        if (bytes is null)
            return;
        photo = bytes;
        Preview = ImageSource.FromStream(() => new MemoryStream(bytes, writable: false));
    });

    [RelayCommand]
    private Task LocateAsync() => RunAsync(async () =>
    {
        var active = RequireSession();
        Confirmation = "";
        var location = await device.LocateAsync();
        CheckSession(active);
        point = location;
        Latitud = location.Latitude.ToString("F6", CultureInfo.InvariantCulture);
        Longitud = location.Longitude.ToString("F6", CultureInfo.InvariantCulture);
    });

    [RelayCommand]
    private Task SaveAsync() => RunAsync(async () =>
    {
        var active = RequireSession();
        Confirmation = "";
        var saved = await store.AddAsync(active.Profile.Id, Nombre, photo, point?.Latitude, point?.Longitude);
        CheckSession(active);
        Personas = [new PersonaItem(saved), .. Personas];
        ClearForm();
        Confirmation = "Persona guardada en este dispositivo.";
    });

    [RelayCommand]
    private Task MapAsync(PersonaItem item) => RunAsync(async () =>
    {
        if (item.Record.OwnerId != RequireSession().Profile.Id)
            throw new InvalidOperationException("La ubicación pertenece a otra cuenta.");
        await Map.Default.OpenAsync(item.Record.Latitud, item.Record.Longitud,
            new MapLaunchOptions { Name = item.Nombre });
    });

    private Session RequireSession() => session.Current is { } active && active.Login.Vencimiento > DateTime.UtcNow
        ? active : throw new InvalidOperationException("Inicia sesión para acceder al registro de personas.");

    private void CheckSession(Session active)
    {
        if (!ReferenceEquals(active, RequireSession()))
            throw new InvalidOperationException("La sesión cambió. Vuelve a abrir el registro.");
    }

    private void ClearForm()
    {
        Nombre = "";
        photo = null;
        Preview = null;
        point = null;
        Latitud = Longitud = "—";
    }
}
