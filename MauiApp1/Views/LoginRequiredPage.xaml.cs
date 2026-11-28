namespace MauiApp1;

/// <summary>
/// Strona informacyjna wyświetlana niezalogowanemu użytkownikowi przy próbie dostępu do funkcji wymagających konta (np. Moja Róża).
/// Udostępnia bezpośrednie przyciski nawigacyjne pozwalające przejść do ekranu logowania lub utworzenia nowego konta.
/// </summary>
public partial class LoginRequiredPage : ContentPage
{
    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="LoginRequiredPage"/> i ładuje układ kontrolek z pliku XAML.
    /// </summary>
    public LoginRequiredPage()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku logowania na ekranie wymaganego uwierzytelnienia.
    /// Przekierowuje użytkownika za pomocą nawigacji Shell do strony <c>Login</c>.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku logowania wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void OnLoginClicked(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("Login");
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku rejestracji na ekranie wymaganego uwierzytelnienia.
    /// Przekierowuje użytkownika za pomocą nawigacji Shell do formularza tworzenia konta <c>Register</c>.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku rejestracji wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void OnRegisterClicked(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("Register");
    }
}
