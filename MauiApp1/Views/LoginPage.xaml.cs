using MauiApp1.Services;

namespace MauiApp1;

/// <summary>
/// Strona uwierzytelniania umożliwiająca użytkownikowi zalogowanie się do konta za pomocą adresu e-mail i hasła.
/// Automatycznie przekierowuje zalogowanych już użytkowników do profilu oraz udostępnia nawigację do formularza rejestracji.
/// </summary>
public partial class LoginPage : ContentPage
{
    private readonly AuthService _authService;
    private bool _isBusy;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="LoginPage"/> oraz komponenty wizualne XAML.
    /// Zapisuje referencję do serwisu uwierzytelniania i weryfikuje, czy w pamięci urządzenia znajduje się już ważny token sesji.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania obsługujący logowanie i zarządzanie tokenem JWT.</param>
    public LoginPage(AuthService authService)
    {
        _authService = authService;
        CheckLoginStatus();
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony logowania.
    /// Usuwa z preferencji tymczasowe dane wybranej wcześniej parafii (<c>ParishId</c> oraz <c>ParishName</c>), aby nie wpływały na kolejne operacje rejestracji.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        Preferences.Remove("ParishId");
        Preferences.Remove("ParishName");
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku logowania i przesyła wprowadzone poświadczenia do serwisu uwierzytelniania.
    /// W przypadku powodzenia zdejmuje stronę logowania ze stosu nawigacji, otwiera widok <c>Profile</c>, a w razie problemów wyświetla odpowiedni alert błędu.
    /// </summary>
    /// <param name="sender">Przycisk formularza inicjujący proces logowania.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnLoginClicked(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        try
        {
            bool success = await _authService.LoginAsync(EmailEntry.Text, PasswordEntry.Text);

            if (success)
            {
                await DisplayAlertAsync("Sukces", "Zalogowano!", "OK");
                var stack = Shell.Current.Navigation.NavigationStack.ToArray();
                Shell.Current.Navigation.RemovePage(stack[stack.Length - 1]);

                await Shell.Current.GoToAsync("Profile");
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Nieprawidłowe dane", "OK");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            await DisplayAlertAsync("Błąd połączenia", "Sprawdź połączenie z internetem i spróbuj ponownie.", "OK");
        }
        catch (Exception)
        {
            await DisplayAlertAsync("Błąd logowania", "Nie udało się zalogować. Spróbuj ponownie.", "OK");
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Sprawdza asynchronicznie, czy użytkownik posiada zapisany i aktywny token uwierzytelniający.
    /// Jeżeli sesja jest aktywna, pomija ekran logowania i automatycznie nawiguje bezpośrednio do strony <c>Profile</c>.
    /// </summary>
    private async void CheckLoginStatus()
    {
        bool hasToken = await _authService.CheckAndSetTokenAsync();
        if (hasToken)
        {
            await Shell.Current.GoToAsync("Profile");
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku przejścia do rejestracji nowego konta.
    /// Przekierowuje użytkownika za pomocą nawigacji Shell do trasy <c>Register</c>.
    /// </summary>
    /// <param name="sender">Przycisk lub odnośnik wywołujący otwarcie strony rejestracji.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia kontrolki.</param>
    private async void OnRegisterClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("Register");
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku powrotu w nagłówku strony logowania.
    /// Cofa użytkownika do poprzedniej strony na stosie nawigacji bez dodatkowej animacji przejścia.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku Wstecz wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void BackButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("..", false);
    }
}
