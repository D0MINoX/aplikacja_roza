using CommunityToolkit.Maui.Extensions;
using MauiApp1.Components;
using MauiApp1.Models;
using MauiApp1.Services;
using System.Text.RegularExpressions;

namespace MauiApp1;

/// <summary>
/// Strona rejestracji umożliwiająca założenie nowego konta użytkownika w aplikacji.
/// Obsługuje walidację danych osobowych, adresu e-mail i zgodności haseł, opcjonalny wybór parafii w oknie modalnym oraz rejestrację akceptacji regulaminu wraz z adresem IP.
/// </summary>
public partial class RegisterPage : ContentPage
{
    private readonly AuthService _authService;
    private readonly ParishService _parishService;
    private List<Parish> parishes;
    private bool _isBusy;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="RegisterPage"/> oraz tworzy kontrolki zdefiniowane w pliku XAML.
    /// Zapisuje wstrzyknięte serwisy uwierzytelniania i parafii wymagane podczas procesu rejestracji konta.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania realizujący utworzenie nowego konta w API.</param>
    /// <param name="parishService">Serwis pobierający listę parafii dostępnych do wyboru podczas rejestracji.</param>
    public RegisterPage(AuthService authService, ParishService parishService)
    {
        _authService = authService;
        _parishService = parishService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy każdym wyświetleniu strony rejestracji.
    /// Pobiera w tle listę parafii i aktualizuje tekst oraz kolor etykiety <c>ParishLabel</c> na podstawie parafii zapisanej w preferencjach przez okno wyboru.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        LoadParish();
        _isBusy = false;
        string selectedParish = Preferences.Get("ParishName", "Nie wybieraj żadnej parafi");
        if (selectedParish == "Nie wybieraj żadnej parafi")
        {
            ParishLabel.Text = "Wybierz Swoją parafie";
            if (Application.Current.Resources.TryGetValue("FadedText", out var value))
            {
                var color = (Color)value;
                ParishLabel.TextColor = color;
            }
        }
        else
        {
            ParishLabel.Text = selectedParish;
            if (Application.Current.Resources.TryGetValue("Text", out var value))
            {
                var color = (Color)value;
                ParishLabel.TextColor = color;
            }
        }
    }

    /// <summary>
    /// Pobiera z serwera pełną listę zarejestrowanych parafii i zapisuje ją w polu <c>parishes</c> na potrzeby okna wyboru.
    /// W przypadku błędu komunikacji wyświetla okno ostrzegawcze z opisem problemu zwróconym przez serwis.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące pobieranie listy parafii z API.</returns>
    private async Task LoadParish()
    {
        var result = await _parishService.AllParish();
        if (result.isSuccess)
        {
            parishes = result.Data;
        }
        else
        {
            await DisplayAlertAsync("Błąd", $"Nie można załadować parafii: {result.ErrorMessage}", "OK");
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku utworzenia nowego konta użytkownika.
    /// Sprawdza kompletność pól, akceptację regulaminu, format e-maila oraz identyczność haseł, pobiera publiczny adres IP dla rejestru zgód i po udanej rejestracji wraca do poprzedniej strony.
    /// </summary>
    /// <param name="sender">Przycisk formularza zatwierdzający rejestrację użytkownika.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Register_Clicked(object sender, EventArgs e)
    {
        string name = NameEntry.Text;
        string surname = SurnameEntry.Text;
        string email = EmailEntry.Text;
        string password = PasswordEntry.Text;
        string passwordRetype = PasswordRetype.Text;
        int selectedParish = Preferences.Get("ParishId", 0);
        Preferences.Remove("ParishId");
        Preferences.Remove("ParishName");

        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(surname) || string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(passwordRetype))
        {
            await DisplayAlertAsync("Błąd", "Każede pole musi zostać wypełnione", "OK");
            return;
        }
        else if (!AcceptTermsCheckBox.IsChecked)
        {
            await DisplayAlertAsync("Błąd", "Tworzenie konta wymaga akceptacji regulaminu", "OK");
            return;
        }
        else if (!ValidateEmail(email.Trim()))
        {
            await DisplayAlertAsync("Błąd", "Podaj poprawny adres e-mail", "OK");
            return;
        }
        else if (password != passwordRetype)
        {
            await DisplayAlertAsync("Błąd", "Hasła są różne", "OK");
            return;
        }
        else
        {
            string publicIp;
            try
            {
                using var client = new HttpClient();
                publicIp = await client.GetStringAsync("https://api.ipify.org");
                publicIp = publicIp.Trim();
            }
            catch
            {
                await DisplayAlertAsync("Błąd", "Błąd podczas pobierania IP", "OK");
                return;
            }

            bool isSuccess;
            if (selectedParish == 0)
            {
                isSuccess = await _authService.RegisterAsync(name, surname, email, password, null, publicIp);
            }
            else
            {
                isSuccess = await _authService.RegisterAsync(name, surname, email, password, selectedParish, publicIp);
            }

            if (isSuccess)
            {
                await DisplayAlertAsync("Sukces", "Konto zostało utworzone!", "OK");
                await Shell.Current.GoToAsync("..");
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Rejestracja nie powiodła się. Może ten użytkownik już istnieje?", "OK");
            }
        }
    }

    /// <summary>
    /// Weryfikuje za pomocą wyrażenia regularnego, czy przekazany ciąg znaków ma postać poprawnego adresu e-mail.
    /// Sprawdza obecność nazwy użytkownika, znaku <c>@</c> oraz części domenowej z kropką bez białych znaków.
    /// </summary>
    /// <param name="email">Adres poczty elektronicznej do sprawdzenia.</param>
    /// <returns>Wartość <see langword="true"/>, jeśli adres spełnia wzorzec poprawnego e-maila; w przeciwnym razie <see langword="false"/>.</returns>
    public static bool ValidateEmail(string email)
    {
        string pattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
        return Regex.IsMatch(email, pattern, RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// Obsługuje dotknięcie pola wyboru parafii na formularzu rejestracji.
    /// Odświeża listę parafii i wyświetla okno modalne <see cref="ParishPickerPopup"/>, pozwalające wskazać parafię lub pominąć jej wybór.
    /// </summary>
    /// <param name="sender">Kontrolka pola parafii wywołująca otwarcie okna wyboru.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void ParishTapped(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        LoadParish();

        if (parishes == null || parishes.Count < 1)
        {
            _isBusy = false;
            return;
        }

        await this.ShowPopupAsync(new ParishPickerPopup(parishes));

        _isBusy = false;
    }

    /// <summary>
    /// Obsługuje dotknięcie odnośnika prowadzącego do treści regulaminu serwisu.
    /// Uruchamia domyślną przeglądarkę systemową pod adresem internetowym sekcji regulaminu.
    /// </summary>
    /// <param name="sender">Kontrolka etykiety lub przycisku otwierająca regulamin.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void OpenRegulamin_Tapped(object sender, EventArgs e)
    {
        await Launcher.Default.OpenAsync("https://info.rosaryapi.pl/#regulamin");
    }

    /// <summary>
    /// Obsługuje dotknięcie odnośnika prowadzącego do polityki prywatności aplikacji.
    /// Otwiera w zewnętrznej przeglądarce systemowej stronę informacyjną dotyczącą przetwarzania danych osobowych.
    /// </summary>
    /// <param name="sender">Kontrolka etykiety lub przycisku otwierająca politykę prywatności.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void OpenPrywatnosc_Tapped(object sender, EventArgs e)
    {
        await Launcher.Default.OpenAsync("https://info.rosaryapi.pl/#prywatnosc");
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku powrotu w nagłówku strony rejestracji.
    /// Cofa użytkownika do poprzedniej strony na stosie nawigacji bez animacji.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku Wstecz wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void BackButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("..", false);
    }
}
