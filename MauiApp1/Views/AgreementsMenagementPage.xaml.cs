using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona administracyjna służąca do przeglądania rejestru zgód udzielonych przez użytkowników aplikacji.
/// Prezentuje w widoku listy dane pobrane z serwera API dotyczące akceptacji regulaminu oraz polityki prywatności.
/// </summary>
public partial class AgreementsMenagementPage : ContentPage
{
    private readonly AdminService _adminService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="AgreementsMenagementPage"/> i ładuje definicję widoku XAML.
    /// Zachowuje instancję serwisu administracyjnego wykorzystywaną do pobrania wykazu zgód użytkowników.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny realizujący zapytania do API dotyczące zgód użytkowników.</param>
    public AgreementsMenagementPage(AdminService adminService)
    {
        _adminService = adminService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie pojawienia się strony na ekranie.
    /// Inicjuje asynchroniczne pobranie i odświeżenie listy zgód użytkowników z serwera.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        LoadUsersConsent();
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę zgód wyrażonych przez użytkowników i wiąże ją ze źródłem danych kontrolki <c>UsersList</c>.
    /// W przypadku błędu komunikacji z API wyświetla okno komunikatu z treścią błędu i czyści zawartość listy.
    /// </summary>
    private async void LoadUsersConsent()
    {
        var result = await _adminService.AdminConsentsShow();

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
