using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona administracyjna umożliwiająca zelatorowi lub administratorowi zarządzanie listą członków wskazanej róży różańcowej.
/// Pozwala zatwierdzać oczekujące prośby użytkowników o przyjęcie do róży oraz usuwać członków z grupy.
/// </summary>
[QueryProperty(nameof(RosaryId), "RosaryId")]
public partial class UserVerificationPage : ContentPage
{
    private readonly AdminService _adminService;

    public int RosaryId { get; set; }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="UserVerificationPage"/> oraz ładuje definicję kontrolek z pliku XAML.
    /// Zapisuje referencję do serwisu administracyjnego wykorzystywanego do weryfikacji i usuwania członków róży.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny komunikujący się z API w zakresie członków róży.</param>
    public UserVerificationPage(AdminService adminService)
    {
        _adminService = adminService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie wyświetlenia strony weryfikacji członków.
    /// Jeżeli przekazano prawidłowy identyfikator róży (<see cref="RosaryId"/>), pobiera z serwera listę przypisanych do niej użytkowników.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (RosaryId != 0)
        {
            LoadUsers(RosaryId);
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku weryfikacji oczekującego kandydata do róży różańcowej.
    /// Wyświetla okno potwierdzenia, a po akceptacji zatwierdza członkostwo użytkownika na serwerze i odświeża listę członków.
    /// </summary>
    /// <param name="sender">Przycisk weryfikacji powiązany kontekstem danych z obiektem <see cref="AdminUserView"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnVerifyClicked(object sender, EventArgs e)
    {
        var button = sender as Button;
        var user = button.BindingContext as AdminUserView;

        var confirm = await DisplayAlertAsync("Weryfikacja", $"Czy chcesz zweryfikować {user.UserName}?", "Tak", "Nie");
        if (confirm)
        {
            await _adminService.VerifyUser(user.UserId, RosaryId);

            // Odśwież listę
            LoadUsers(RosaryId);
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku usunięcia wybranego użytkownika ze składu róży różańcowej.
    /// Po uzyskaniu potwierdzenia w oknie ostrzegawczym wywołuje usunięcie członka z róży w API i przeładowuje widok listy.
    /// </summary>
    /// <param name="sender">Przycisk usuwania powiązany kontekstem danych z obiektem <see cref="AdminUserView"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        var button = sender as Button;
        var user = button.BindingContext as AdminUserView;

        bool confirm = await DisplayAlertAsync("UWAGA", $"Czy na pewno usunąć użytkownika {user.UserName}?", "USUŃ", "Anuluj");
        if (confirm)
        {
            await _adminService.DeleteUser(user.UserId, RosaryId);
            LoadUsers(RosaryId);
        }
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę członków oraz kandydatów dla róży o podanym identyfikatorze i przypisuje ją do kontrolki <c>UsersList</c>.
    /// W przypadku niepowodzenia zapytania wyświetla komunikat błędu i czyści zawartość listy.
    /// </summary>
    /// <param name="id">Identyfikator róży różańcowej, której członkowie mają zostać wczytani.</param>
    private async void LoadUsers(int id)
    {
        var result = await _adminService.AdminUsers(id);

        if (result.isSuccess)
        {
            UsersList.ItemsSource = result.Data;
        }
        else
        {
            await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
            UsersList.ItemsSource = null;
        }
    }
}
