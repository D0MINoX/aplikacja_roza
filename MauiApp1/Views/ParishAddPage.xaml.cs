using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego umożliwiająca zarejestrowanie nowej parafii w systemie.
/// Pozwala wprowadzić nazwę parafii oraz wskazać z listy dostępnych użytkowników jej zelatora głównego.
/// </summary>
public partial class ParishAddPage : ContentPage
{
    private readonly AdminService _adminService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ParishAddPage"/> oraz powiązane kontrolki interfejsu XAML.
    /// Zapisuje referencję do serwisu administracyjnego realizującego pobieranie zelatorów i rejestrację parafii.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny komunikujący się z punktami końcowymi API parafii i użytkowników.</param>
    public ParishAddPage(AdminService adminService)
    {
        _adminService = adminService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy pojawieniu się strony dodawania parafii.
    /// Uruchamia pobranie listy użytkowników mogących pełnić funkcję zelatora głównego.
    /// </summary>
    protected override void OnAppearing()
    {
        LoadUsers();
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę zelatorów głównych i formatuje ich dane na potrzeby kontrolki <c>ZelatorPicker</c>.
    /// W razie błędu odpowiedzi z API wyświetla okno komunikatu i czyści źródło elementów listy rozwijanej.
    /// </summary>
    private async void LoadUsers()
    {
        var result = await _adminService.AdminMainZelators();

        if (result.isSuccess)
        {
            var namesList = result.Data
                .Select(user => $"{user.UserId} {user.UserName} {user.UserSurname}")
                .ToList();
            ZelatorPicker.ItemsSource = namesList;
        }
        else
        {
            await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
            ZelatorPicker.ItemsSource = null;
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku utworzenia nowej parafii.
    /// Odczytuje wpisaną nazwę oraz identyfikator wybranego zelatora głównego, wysyła żądanie utworzenia parafii do API i prezentuje komunikat z wynikiem operacji.
    /// </summary>
    /// <param name="sender">Przycisk formularza zatwierdzający rejestrację nowej parafii.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Register_Clicked(object sender, EventArgs e)
    {
        string Name = NameEntry.Text;
        int zelator = int.Parse(ZelatorPicker.SelectedItem.ToString().Split(" ")[0]);
        bool isSuccess = await _adminService.AddParish(Name, zelator);
        if (isSuccess)
        {
            await DisplayAlertAsync("Sukces", "Parafia została utworzona!", "OK");
        }
        else
        {
            await DisplayAlertAsync("Błąd", "Rejestracja nie powiodła się. Może parafia już istnieje", "OK");
            ZelatorPicker.ItemsSource = null;
        }
    }
}
