using MauiApp1.Models;
using MauiApp1.Services;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego przeznaczona do obsługi zgłoszeń błędów nadesłanych przez użytkowników aplikacji.
/// Pozwala przeglądać treść raportów oraz aktualizować ich statusy procesowania (Nowe, Odebrane, Zamknięte) bezpośrednio na liście.
/// </summary>
public partial class ErrorManagementPage : ContentPage
{
    private readonly ErrorService _errorService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ErrorManagementPage"/> wraz z elementami interfejsu XAML.
    /// Przypisuje wstrzyknięty serwis obsługi błędów wykorzystywany do komunikacji z serwerem API.
    /// </summary>
    /// <param name="errorService">Serwis odpowiedzialny za pobieranie zgłoszeń błędów oraz aktualizację ich statusów.</param>
    public ErrorManagementPage(ErrorService errorService)
    {
        InitializeComponent();
        _errorService = errorService;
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
    /// Pobiera z serwera komplet zgłoszeń błędów za pośrednictwem <see cref="ErrorService"/> i aktualizuje widok kolekcji <c>ErrorsList</c>.
    /// W razie niepowodzenia odpowiedzi API lub wystąpienia wyjątku sieciowego wyświetla użytkownikowi stosowny komunikat o błędzie.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące operację pobierania i bindowania listy zgłoszeń.</returns>
    private async Task LoadErrors()
    {
        try
        {
            var result = await _errorService.GetAllErrorsAsync();
            if (result.isSuccess)
            {
                ErrorsList.ItemsSource = result.Data; // Zaktualizowanie elementów CollectionView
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
    /// Obsługuje kliknięcie przycisku edycji przy pojedynczym zgłoszeniu błędu.
    /// Ustawia listę dopuszczalnych statusów zgłoszenia i przełącza wybrany element w tryb edycji na liście.
    /// </summary>
    /// <param name="sender">Przycisk edycji zawierający w <c>CommandParameter</c> obiekt zgłoszenia <see cref="ErrorReport"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void OnEditClicked(object sender, EventArgs e)
    {
        var button = sender as Button;
        var error = button?.CommandParameter as ErrorReport;

        if (error != null)
        {
            // Tworzymy sztywną listę statusów dla bieżącego zgłoszenia
            error.AvailableStatuses = new List<string>
            {
                "Nowe",
                "Odebrane",
                "Zamknięte"
            };

            // Przełącz do trybu edycji
            error.IsEditing = true;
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
        var button = sender as Button;
        var error = button?.CommandParameter as ErrorReport;

        if (error == null)
        {
            return;
        }

        bool confirm = await DisplayAlertAsync(
            "Potwierdzenie",
            $"Czy na pewno zapisać zmiany dla zgłoszenia o ID {error.Id}?",
            "Tak",
            "Nie");

        if (confirm)
        {
            var result = await _errorService.UpdateErrorStatusAsync(error.Id, error.Status.ToString());

            if (result.isSuccess)
            {
                await DisplayAlertAsync("INFO", "Pomyślnie zaktualizowano status zgłoszenia.", "OK");
                error.IsEditing = false; // Wyłączenie trybu edycji
                await LoadErrors();
            }
            else
            {
                await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
            }
        }
        else
        {
            error.IsEditing = false; // Anulowanie edycji
        }
    }
}
