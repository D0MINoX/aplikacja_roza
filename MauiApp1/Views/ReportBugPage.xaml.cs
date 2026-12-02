using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona formularza umożliwiającego użytkownikowi zgłoszenie napotkanego błędu lub nieprawidłowości w działaniu aplikacji.
/// Pozwala podać opcjonalną nazwę ekranu, szczegółowy opis usterki oraz numer telefonu kontaktowego i przesyła raport do serwera API.
/// </summary>
public partial class ReportBugPage : ContentPage
{
    private readonly ErrorService _errorService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ReportBugPage"/> oraz ładuje definicję kontrolek XAML.
    /// Zapisuje referencję do serwisu błędów odpowiedzialnego za wysyłanie zgłoszeń do backendu.
    /// </summary>
    /// <param name="errorService">Serwis komunikacji z API obsługujący rejestrowanie raportów o błędach.</param>
    public ReportBugPage(ErrorService errorService)
    {
        _errorService = errorService;
        InitializeComponent();
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku wysyłającego formularz zgłoszenia błędu.
    /// Sprawdza obecność wymaganego opisu, łączy go z opcjonalną nazwą strony w obiekcie <see cref="ErrorReport"/>, wysyła zgłoszenie do API i wyświetla komunikat potwierdzający lub informację o błędzie.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku wysyłania raportu wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void SendReport_Tapped(object sender, TappedEventArgs e)
    {
        string? description = Description.Text?.Trim();
        if (string.IsNullOrWhiteSpace(description))
        {
            await DisplayAlertAsync("Błąd", "Musisz podać opis błędu!", "OK");
            return;
        }

        string? pageName = PageName.Text?.Trim();
        string errorMessage = string.IsNullOrEmpty(pageName)
            ? description
            : $"{pageName}: {description}";

        ErrorReport errorReport = new ErrorReport
        {
            ErrorMessage = errorMessage,
            UserPhone = Phone.Text?.Trim()
        };

        var response = await _errorService.SubmitErrorAsync(errorReport);

        if (response.isSuccess)
        {
            await DisplayAlertAsync("Sukces", "Twoje zgłoszenie zostało wysłane. Dziękujemy za pomoc", "OK");
        }
        else
        {
            string error = response.ErrorMessage;
            await DisplayAlertAsync("Błąd", $"Coś poszło nie tak: {error}", "OK");
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku powrotu w nagłówku formularza zgłaszania błędu.
    /// Cofa nawigację Shell do poprzedniego ekranu (np. ustawień) bez animacji przejścia.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku Wstecz wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void BackButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("..", false);
    }

    /// <summary>
    /// Otwiera w domyślnej przeglądarce systemowej Politykę Prywatności aplikacji.
    /// </summary>
    /// <param name="sender">Element odnośnika wywołujący otwarcie dokumentu.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void OpenPrivacyPolicy_Tapped(object sender, TappedEventArgs e)
    {
        await Launcher.Default.OpenAsync("https://info.rosaryapi.pl/#prywatnosc");
    }
}
