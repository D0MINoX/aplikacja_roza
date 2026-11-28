using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona administracyjna służąca do przeglądania i filtrowania rejestru zgód udzielonych przez użytkowników aplikacji oraz uczestników zewnętrznych SMS.
/// Automatycznie dopasowuje układ listy pomiędzy widokiem kart na telefonach a przejrzystą tabelą na ekranach desktopowych.
/// </summary>
public partial class AgreementsMenagementPage : ContentPage
{
    private const double DesktopBreakpointWidth = 760;

    private readonly AdminService _adminService;
    private List<UserConsent> _allConsents = new();
    private bool? _isDesktopLayout;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="AgreementsMenagementPage"/> i ładuje definicję widoku XAML.
    /// Zachowuje instancję serwisu administracyjnego wykorzystywaną do pobrania wykazu zgód użytkowników.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny realizujący zapytania do API dotyczące zgód użytkowników.</param>
    public AgreementsMenagementPage(AdminService adminService)
    {
        _adminService = adminService;
        InitializeComponent();
        ApplyResponsiveTemplate(DeviceInfo.Current.Idiom == DeviceIdiom.Desktop);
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
    /// Dostosowuje szablon elementów listy (karty mobilne vs tabela desktopowa) przy zmianie szerokości okna.
    /// </summary>
    /// <param name="width">Nowa szerokość strony.</param>
    /// <param name="height">Nowa wysokość strony.</param>
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width > 0)
        {
            ApplyResponsiveTemplate(width >= DesktopBreakpointWidth);
        }
    }

    /// <summary>
    /// Przełącza szablon kontrolki <c>UsersList</c> oraz widoczność nagłówka kolumn pomiędzy trybem mobilnym a desktopowym.
    /// </summary>
    /// <param name="isDesktop">Określa, czy zastosować układ tabelaryczny dla szerszych ekranów.</param>
    private void ApplyResponsiveTemplate(bool isDesktop)
    {
        if (_isDesktopLayout == isDesktop)
        {
            return;
        }

        _isDesktopLayout = isDesktop;
        DesktopHeader.IsVisible = isDesktop;
        UsersList.ItemTemplate = (DataTemplate)Resources[isDesktop ? "DesktopConsentTemplate" : "CompactConsentTemplate"];
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę zgód wyrażonych przez użytkowników, sortuje je od najnowszych i nakłada bieżący filtr wyszukiwania.
    /// W przypadku błędu komunikacji z API wyświetla okno komunikatu z treścią błędu i czyści zawartość listy.
    /// </summary>
    private async void LoadUsersConsent()
    {
        var result = await _adminService.AdminConsentsShow();

        if (result.isSuccess && result.Data != null)
        {
            _allConsents = result.Data
                .OrderByDescending(c => c.CreatedAt)
                .ToList();
            ApplyFilter(ConsentSearchBar?.Text);
        }
        else
        {
            await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
            _allConsents = new List<UserConsent>();
            ApplyFilter(null);
        }
    }

    /// <summary>
    /// Obsługuje zmianę tekstu w polu wyszukiwania i na bieżąco filtruje wyświetlane wpisy zgód.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="SearchBar"/> wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia zmiany tekstu.</param>
    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(e.NewTextValue);
    }

    /// <summary>
    /// Filtruje pełną listę zgód według podmiotu, rodzaju zgody, wersji dokumentu, statusu lub adresu IP oraz aktualizuje licznik wpisów.
    /// </summary>
    /// <param name="query">Wpisana przez administratora fraza wyszukiwania.</param>
    private void ApplyFilter(string? query)
    {
        List<UserConsent> filtered;
        if (string.IsNullOrWhiteSpace(query))
        {
            filtered = _allConsents;
        }
        else
        {
            string needle = query.Trim();
            filtered = _allConsents
                .Where(c =>
                    c.SubjectDisplay.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || c.ConsentTypeDisplay.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || (c.ConsentType?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (c.DocumentVersion?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || c.StatusDisplay.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || (c.IpAddress?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        UsersList.ItemsSource = filtered;
        CountBadgeLabel.Text = filtered.Count == _allConsents.Count
            ? $"Zgody: {filtered.Count}"
            : $"{filtered.Count} / {_allConsents.Count}";
    }
}
