using MauiApp1.Models;
using MauiApp1.Services;
using System.Text.RegularExpressions;

namespace MauiApp1.Views;

/// <summary>
/// Strona zarządzania zewnętrznymi numerami telefonów członków wybranej róży różańcowej, którzy nie korzystają bezpośrednio z aplikacji.
/// Umożliwia przeglądanie listy numerów SMS, edycję danych osobowych i numeru telefonu, usuwanie wpisów oraz rejestrację nowych członków z potwierdzeniem zgody RODO.
/// </summary>
[QueryProperty(nameof(RosaryId), "RosaryId")]
public partial class ExternalNumbersMenagementPage : ContentPage
{
    private readonly MessagesService _messegesService;
    private readonly AdminService _adminService;

    public int RosaryId { get; set; }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ExternalNumbersMenagementPage"/> oraz powiązane kontrolki XAML.
    /// Zapisuje referencje do serwisów wiadomości i administracji wykorzystywanych do pobierania oraz modyfikacji numerów zewnętrznych.
    /// </summary>
    /// <param name="messegesService">Serwis wiadomości udostępniający listę numerów zewnętrznych przypisanych do róży.</param>
    /// <param name="adminService">Serwis administracyjny realizujący dodawanie, edycję i usuwanie członków zewnętrznych.</param>
    public ExternalNumbersMenagementPage(MessagesService messegesService, AdminService adminService)
    {
        InitializeComponent();
        _messegesService = messegesService;
        _adminService = adminService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony na ekranie.
    /// Inicjuje pobranie z serwera aktualnej listy zewnętrznych numerów telefonów dla wybranej róży różańcowej.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        LoadNumbers();
    }

    /// <summary>
    /// Pobiera z serwera listę zewnętrznych członków róży o identyfikatorze <see cref="RosaryId"/> i przypisuje ją do kontrolki <c>NumbersList</c>.
    /// W razie wystąpienia wyjątku wyświetla okno dialogowe z opisem napotkanego błędu.
    /// </summary>
    private async void LoadNumbers()
    {
        try
        {
            var result = await _messegesService.getAdminExternalNumbers(RosaryId);
            NumbersList.ItemsSource = result;
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd", ex.Message, "OK");
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku usunięcia wybranego członka zewnętrznego z listy.
    /// Wyświetla okno ostrzegawcze z prośbą o potwierdzenie, a po akceptacji usuwa numer przez API i odświeża widok listy.
    /// </summary>
    /// <param name="sender">Przycisk usuwania powiązany kontekstem bindowania z obiektem <see cref="ExternalNumber"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        var button = sender as Button;
        var user = button.BindingContext as ExternalNumber;

        bool confirm = await DisplayAlertAsync(
            "UWAGA",
            $"Czy na pewno usunąć użytkownika {user.Name} {user.Surname}?",
            "USUŃ",
            "Anuluj");
        if (confirm)
        {
            await _adminService.DeleteExternalNumber(user.Id, RosaryId);
            LoadNumbers();
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku edycji przy wybranym numerze zewnętrznym.
    /// Odblokowuje pola edycyjne danego wiersza na liście poprzez ustawienie właściwości <c>IsEditing</c> na wartość <see langword="true"/>.
    /// </summary>
    /// <param name="sender">Przycisk edycji zawierający w <c>CommandParameter</c> edytowany wpis <see cref="ExternalNumber"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void OnEditClicked(object sender, EventArgs e)
    {
        var button = sender as Button;
        var user = button?.CommandParameter as ExternalNumber;

        if (user != null)
        {
            user.IsEditing = true;
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku zapisu zmodyfikowanych danych członka zewnętrznego.
    /// Po potwierdzeniu przez użytkownika przesyła zaktualizowane imię, nazwisko oraz numer telefonu do serwera API, wyłącza tryb edycji i przeładowuje listę.
    /// </summary>
    /// <param name="sender">Przycisk zapisu zawierający w <c>CommandParameter</c> zmieniony obiekt <see cref="ExternalNumber"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnSaveClicked(object sender, EventArgs e)
    {
        var user = (sender as Button).CommandParameter as ExternalNumber;

        bool confirm = await DisplayAlertAsync(
            "Potwierdzenie",
            $"Czy na pewno zapisać zmiany dla użytkownika {user.Name} {user.Surname}?",
            "Tak",
            "Anuluj");

        if (confirm)
        {
            bool isSuccess = await _adminService.UpdateExternalMember(
                user.Id,
                user.Name,
                user.Surname,
                user.PhoneNumber);
            if (isSuccess)
            {
                await DisplayAlertAsync("INFO", "Pomyślnie zmieniono dane użytkownika", "OK");
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Wystąpił błąd przy zmianie danych", "OK");
            }

            user.IsEditing = false;
            LoadNumbers();
        }
        else
        {
            user.IsEditing = false;
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie odnośnika do polityki prywatności w formularzu dodawania numeru.
    /// Uruchamia zewnętrzną przeglądarkę systemową kierującą pod adres dokumentu prywatności serwisu.
    /// </summary>
    /// <param name="sender">Kontrolka odnośnika lub przycisku wywołująca otwarcie strony polityki prywatności.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia.</param>
    private async void OpenPrywatnoscClicked(object sender, EventArgs e)
    {
        await Launcher.Default.OpenAsync("https://info.rosaryapi.pl/#prywatnosc");
    }

    /// <summary>
    /// Obsługuje zatwierdzenie formularza rejestracji nowego numeru zewnętrznego w bieżącej róży różańcowej.
    /// Waliduje wypełnienie pól, zaznaczenie zgody i format telefonu, pobiera publiczny adres IP do rejestru zgód, a po pomyślnym zapisie cofa nawigację do poprzedniej strony.
    /// </summary>
    /// <param name="sender">Przycisk zatwierdzający formularz dodawania nowego członka zewnętrznego.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void RegisterClicked(object sender, EventArgs e)
    {
        string name = NameEntry.Text?.Trim();
        string surname = SurnameEntry.Text?.Trim();
        string phone = PhoneEntry.Text?.Trim();

        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(surname) || string.IsNullOrEmpty(phone))
        {
            await DisplayAlertAsync("Błąd", "Każde pole musi zostać wypełnione", "OK");
            return;
        }
        else if (!AcceptTermsCheckBox.IsChecked)
        {
            await DisplayAlertAsync("Błąd", "Dodanie numeru wymaga potwierdzenia zgody", "OK");
            return;
        }
        else if (!ValidatePhoneNumber(phone))
        {
            await DisplayAlertAsync("Błąd", "Podaj poprawny numer telefonu", "OK");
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

            bool isSuccess = await _adminService.RegisterExternalMemberAsync(
                name,
                surname,
                phone,
                RosaryId,
                publicIp);

            if (isSuccess)
            {
                await DisplayAlertAsync("Sukces", "Numer został dodany!", "OK");
                await Shell.Current.GoToAsync("..");
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Dodanie numeru nie powiodło się", "OK");
            }
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie pływającego przycisku akcji (FAB) przełączającego widoczność sekcji dodawania nowego numeru.
    /// Ukrywa lub rozwija formularz <c>newNumber</c> oraz odpowiednio zmienia symbol przycisku pomiędzy znakiem plusa i minusa.
    /// </summary>
    /// <param name="sender">Pływający przycisk akcji wywołujący zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void OnFabClicked(object sender, EventArgs e)
    {
        if (newNumber.IsVisible)
        {
            newNumber.IsVisible = false;
            FabButton.Text = "+";
        }
        else
        {
            newNumber.IsVisible = true;
            FabButton.Text = "-";
        }
    }

    /// <summary>
    /// Weryfikuje poprawność formatu podanego numeru telefonu przed wysłaniem formularza do API.
    /// Usuwa spacje oraz myślniki i sprawdza dopasowanie do dziewięciocyfrowego polskiego numeru telefonu z opcjonalnym prefiksem <c>+48</c>.
    /// </summary>
    /// <param name="phone">Ciąg znaków reprezentujący wprowadzony przez użytkownika numer telefonu.</param>
    /// <returns>Wartość <see langword="true"/>, jeśli numer odpowiada prawidłowemu formatowi; w przeciwnym razie <see langword="false"/>.</returns>
    private bool ValidatePhoneNumber(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return false;
        }

        phone = phone.Replace(" ", "").Replace("-", "");

        // prosty wariant dla polskich numerów
        return Regex.IsMatch(phone, @"^(\+48)?\d{9}$");
    }
}
