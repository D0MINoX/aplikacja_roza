using MauiApp1.Models;
using MauiApp1.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego umożliwiająca utworzenie nowej róży różańcowej w wybranej parafii.
/// W zależności od roli zalogowanego użytkownika (administrator lub zelator główny) udostępnia pełną listę parafii albo automatycznie wybiera parafię zelatora oraz ładuje listę zelatorów.
/// </summary>
[QueryProperty(nameof(UserRole), "UserRole")]
[QueryProperty(nameof(UserId), "UserId")]
public partial class RosaryAddPage : ContentPage
{
    public int UserRole { get; set; }
    public int UserId { get; set; }
    private readonly AdminService _adminService;
    private readonly ParishService _parishService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="RosaryAddPage"/> oraz powiązane elementy widoku XAML.
    /// Zapisuje referencje do serwisów administracji i parafii wykorzystywanych przy wypełnianiu formularza i tworzeniu róży.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny pobierający listę zelatorów oraz rejestrujący nową różę.</param>
    /// <param name="parishService">Serwis parafii dostarczający listę wszystkich parafii lub parafię przypisaną do użytkownika.</param>
    public RosaryAddPage(AdminService adminService, ParishService parishService)
    {
        _adminService = adminService;
        _parishService = parishService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie wyświetlenia strony tworzenia nowej róży.
    /// Uruchamia asynchroniczne ładowanie kandydatów na zelatora oraz listy dostępnych parafii.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        LoadUsers();
        LoadParishes();
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę użytkowników uprawnionych do pełnienia roli zelatora róży i zasila nią kontrolkę <c>ZelatorPicker</c>.
    /// W przypadku błędu odpowiedzi z API wyświetla okno komunikatu i czyści zawartość listy rozwijanej.
    /// </summary>
    private async void LoadUsers()
    {
        var result = await _adminService.AdminZelators();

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
    /// Wypełnia kontrolkę wyboru parafii (<c>ParishPicker</c>) zależnie od roli zalogowanego użytkownika.
    /// Dla głównego administratora (rola 0) pobiera wszystkie parafie w systemie, natomiast dla zelatora głównego wczytuje wyłącznie jego własną parafię i od razu ją zaznacza.
    /// </summary>
    private async void LoadParishes()
    {
        if (UserRole == 0)
        {
            var result = await _parishService.AllParish();
            if (result.isSuccess)
            {
                var namesList = result.Data.Select(parish => $"{parish.Id} {parish.Name}").ToList();
                ParishPicker.ItemsSource = namesList;
            }
            else
            {
                await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
                ParishPicker.ItemsSource = null;
            }
        }
        else
        {
            var result = await _parishService.GetUserParish(UserId);
            if (result.isSuccess)
            {
                var namesList = new List<Parish> { result.Data }.Select(parish => $"{parish.Id} {parish.Name}").ToList();
                ParishPicker.ItemsSource = namesList;
                ParishPicker.SelectedIndex = 0;
            }
            else
            {
                await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
                ParishPicker.ItemsSource = null;
            }
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku zatwierdzającego utworzenie nowej róży różańcowej.
    /// Waliduje nazwę róży, wybraną parafię oraz zelatora, wysyła żądanie rejestracji przez <see cref="AdminService"/> i czyści formularz po powodzeniu.
    /// </summary>
    /// <param name="sender">Przycisk formularza inicjujący utworzenie róży.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Register_Clicked(object sender, EventArgs e)
    {
        string name = NameEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            await DisplayAlertAsync("Brak nazwy", "Wpisz nazwę nowej róży różańcowej.", "OK");
            return;
        }

        if (ParishPicker.SelectedItem == null || !int.TryParse(ParishPicker.SelectedItem.ToString()?.Split(' ')[0], out int parishId) || parishId <= 0)
        {
            await DisplayAlertAsync("Brak parafii", "Wybierz parafię dla nowej róży.", "OK");
            return;
        }

        if (ZelatorPicker.SelectedItem == null || !int.TryParse(ZelatorPicker.SelectedItem.ToString()?.Split(' ')[0], out int zelatorId))
        {
            await DisplayAlertAsync("Brak zelatora", "Wybierz zelatora prowadzącego różę.", "OK");
            return;
        }

        bool isSuccess = await _adminService.RegisterAsync(name, parishId, zelatorId);
        if (isSuccess)
        {
            await DisplayAlertAsync("Sukces", "Róża została utworzona!", "OK");
            NameEntry.Text = string.Empty;
        }
        else
        {
            await DisplayAlertAsync("Błąd", "Rejestracja róży nie powiodła się. Sprawdź, czy róża już nie istnieje.", "OK");
        }
    }
}
