using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego przeznaczona do obsługi zgłoszeń błędów nadesłanych przez użytkowników aplikacji.
/// Udostępnia wyszukiwarkę, filtrowanie po statusie, responsywny widok listy (karty na telefonie / tabela na desktopie) oraz zmianę statusów zgłoszeń.
/// </summary>
public partial class ErrorManagementPage : ContentPage
{
    private const double DesktopBreakpointWidth = 760;

    private readonly ErrorService _errorService;
    private List<ErrorReport> _allErrors = new();
    private bool? _isDesktopLayout;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ErrorManagementPage"/> wraz z elementami interfejsu XAML.
    /// Przypisuje wstrzyknięty serwis obsługi błędów i ustawia domyślny filtr statusów.
    /// </summary>
    /// <param name="errorService">Serwis odpowiedzialny za pobieranie zgłoszeń błędów oraz aktualizację ich statusów.</param>
    public ErrorManagementPage(ErrorService errorService)
    {
        InitializeComponent();
        _errorService = errorService;
        StatusFilterPicker.SelectedIndex = 0;
        ApplyResponsiveTemplate(DeviceInfo.Current.Idiom == DeviceIdiom.Desktop);
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana automatycznie przy wyświetleniu strony zarządzania błędami.
    /// Uruchamia asynchroniczne wczytanie aktualnej listy wszystkich zgłoszeń z serwera.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadErrors();
    }

    /// <summary>
    /// Dostosowuje szablon elementów listy przy zmianie rozmiaru okna pomiędzy kartami mobilnymi a układem tabelarycznym.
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
    /// Przełącza szablon kontrolki <c>ErrorsList</c> oraz widoczność nagłówka kolumn pomiędzy trybem mobilnym a desktopowym.
    /// </summary>
    /// <param name="isDesktop">Określa, czy zastosować układ tabelaryczny.</param>
    private void ApplyResponsiveTemplate(bool isDesktop)
    {
        if (_isDesktopLayout == isDesktop)
        {
            return;
        }

        _isDesktopLayout = isDesktop;
        DesktopHeader.IsVisible = isDesktop;
        ErrorsList.ItemTemplate = (DataTemplate)Resources[isDesktop ? "DesktopErrorTemplate" : "CompactErrorTemplate"];
    }

    /// <summary>
    /// Pobiera z serwera komplet zgłoszeń błędów za pośrednictwem <see cref="ErrorService"/> i nakłada bieżące filtry wyszukiwania.
    /// W razie niepowodzenia odpowiedzi API lub wystąpienia wyjątku sieciowego wyświetla użytkownikowi stosowny komunikat o błędzie.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące operację pobierania i bindowania listy zgłoszeń.</returns>
    private async Task LoadErrors()
    {
        try
        {
            var result = await _errorService.GetAllErrorsAsync();
            if (result.isSuccess && result.Data != null)
            {
                _allErrors = result.Data;
                ApplyFilter();
            }
            else
            {
                await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd", $"Wystąpił błąd podczas ładowania danych: {ex.Message}", "OK");
        }
    }

    /// <summary>
    /// Reaguje na zmianę frazy wyszukiwania lub wybranego filtra statusu i aktualizuje wyświetlaną listę zgłoszeń.
    /// </summary>
    /// <param name="sender">Kontrolka filtra, która wywołała zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia zmiany wartości.</param>
    private void OnFilterChanged(object sender, EventArgs e)
    {
        ApplyFilter();
    }

    /// <summary>
    /// Filtruje pełną listę zgłoszeń według statusu oraz wpisanej frazy wyszukiwania i odświeża licznik.
    /// </summary>
    private void ApplyFilter()
    {
        string? selectedStatus = StatusFilterPicker?.SelectedItem as string;
        string? query = ErrorSearchBar?.Text?.Trim();

        IEnumerable<ErrorReport> items = _allErrors;
        if (!string.IsNullOrWhiteSpace(selectedStatus) && !string.Equals(selectedStatus, "Wszystkie", StringComparison.OrdinalIgnoreCase))
        {
            items = items.Where(e => string.Equals(e.Status, selectedStatus, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            items = items.Where(e =>
                (e.ErrorMessage?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                || (e.UserPhone?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                || (e.Status?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var filtered = items.ToList();
        ErrorsList.ItemsSource = filtered;
        CountBadgeLabel.Text = filtered.Count == _allErrors.Count
            ? $"{filtered.Count}"
            : $"{filtered.Count}/{_allErrors.Count}";
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku edycji przy pojedynczym zgłoszeniu błędu, przełączając wiersz w tryb zmiany statusu.
    /// </summary>
    /// <param name="sender">Przycisk edycji zawierający w <c>CommandParameter</c> obiekt zgłoszenia <see cref="ErrorReport"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void OnEditClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is ErrorReport error)
        {
            error.AvailableStatuses = new List<string> { "Nowe", "Odebrane", "Zamknięte" };
            error.IsEditing = true;
        }
    }

    /// <summary>
    /// Anuluje zmianę statusu wybranego zgłoszenia i odświeża stan z serwera.
    /// </summary>
    /// <param name="sender">Przycisk anulowania edycji.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnCancelEditClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is ErrorReport error)
        {
            error.IsEditing = false;
            await LoadErrors();
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku zapisu zmian dla edytowanego zgłoszenia błędu.
    /// Po uzyskaniu potwierdzenia od administratora wysyła zaktualizowany status do serwera API, zamyka tryb edycji i odświeża listę zgłoszeń.
    /// </summary>
    /// <param name="sender">Przycisk zapisu przechowujący w <c>CommandParameter</c> edytowane zgłoszenie <see cref="ErrorReport"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnSaveClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not ErrorReport error)
        {
            return;
        }

        bool confirm = await DisplayAlertAsync(
            "Potwierdzenie",
            $"Czy na pewno zmienić status zgłoszenia #{error.Id} na \"{error.Status}\"?",
            "Tak",
            "Nie");

        if (confirm)
        {
            var result = await _errorService.UpdateErrorStatusAsync(error.Id, error.Status);
            if (result.isSuccess)
            {
                await DisplayAlertAsync("Zapisano", "Pomyślnie zaktualizowano status zgłoszenia.", "OK");
                error.IsEditing = false;
                await LoadErrors();
            }
            else
            {
                await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
            }
        }
        else
        {
            error.IsEditing = false;
        }
    }
}
