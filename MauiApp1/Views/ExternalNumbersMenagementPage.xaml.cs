using MauiApp1.Models;
using MauiApp1.Services;
using System.Text.RegularExpressions;

namespace MauiApp1.Views;

/// <summary>
/// Strona zarządzania zewnętrznymi numerami telefonów członków wybranej róży różańcowej, którzy nie korzystają bezpośrednio z aplikacji.
/// Udostępnia wyszukiwarkę, responsywny układ listy (karty na telefonie / tabela na desktopie), edycję danych i numeru telefonu, usuwanie wpisów oraz dodawanie nowych osób z potwierdzeniem zgody RODO.
/// </summary>
[QueryProperty(nameof(RosaryId), "RosaryId")]
public partial class ExternalNumbersMenagementPage : ContentPage
{
    private const double DesktopBreakpointWidth = 760;

    private readonly MessagesService _messegesService;
    private readonly AdminService _adminService;
    private List<ExternalNumber> _allNumbers = new();
    private bool? _isDesktopLayout;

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
        ApplyResponsiveTemplate(DeviceInfo.Current.Idiom == DeviceIdiom.Desktop);
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony na ekranie.
    /// Inicjuje pobranie z serwera aktualnej listy zewnętrznych numerów telefonów dla wybranej róży różańcowej.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        LoadNumbers();
    }

    /// <summary>
    /// Dostosowuje szablon elementów listy przy zmianie rozmiaru okna pomiędzy układem kart mobilnych a tabelą desktopową.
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
    /// Przełącza szablon kontrolki <c>NumbersList</c> oraz widoczność nagłówka kolumn pomiędzy trybem mobilnym a desktopowym.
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
        NumbersList.ItemTemplate = (DataTemplate)Resources[isDesktop ? "DesktopNumberTemplate" : "CompactNumberTemplate"];
    }

    /// <summary>
    /// Pobiera z serwera listę zewnętrznych członków róży o identyfikatorze <see cref="RosaryId"/> i nakłada bieżący filtr wyszukiwania.
    /// W razie wystąpienia wyjątku wyświetla okno dialogowe z opisem napotkanego błędu.
    /// </summary>
    private async void LoadNumbers()
    {
        try
        {
            var result = await _messegesService.getAdminExternalNumbers(RosaryId);
            _allNumbers = result ?? new List<ExternalNumber>();
            ApplyFilter(NumbersSearchBar?.Text);
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd", ex.Message, "OK");
        }
    }

    /// <summary>
    /// Obsługuje zmianę tekstu w polu wyszukiwania i na bieżąco filtruje wyświetlane kontakty SMS.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="SearchBar"/> wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia zmiany tekstu.</param>
    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(e.NewTextValue);
    }

    /// <summary>
    /// Filtruje pełną listę numerów zewnętrznych po imieniu, nazwisku lub numerze telefonu oraz aktualizuje licznik wpisów.
    /// </summary>
    /// <param name="query">Fraza wyszukiwania wpisana przez administratora lub zelatora.</param>
    private void ApplyFilter(string? query)
    {
        List<ExternalNumber> filtered;
        if (string.IsNullOrWhiteSpace(query))
        {
            filtered = _allNumbers;
        }
        else
        {
            string needle = query.Trim();
            filtered = _allNumbers
                .Where(n =>
                    (n.Name?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (n.Surname?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (n.PhoneNumber?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false))
                .ToList();
        }

        NumbersList.ItemsSource = filtered;
        CountBadgeLabel.Text = filtered.Count == _allNumbers.Count
            ? $"Numery: {filtered.Count}"
            : $"{filtered.Count} / {_allNumbers.Count}";
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku usunięcia wybranego członka zewnętrznego z listy.
    /// Wyświetla okno ostrzegawcze z prośbą o potwierdzenie, a po akceptacji usuwa numer przez API i odświeża widok listy.
    /// </summary>
    /// <param name="sender">Przycisk usuwania powiązany z obiektem <see cref="ExternalNumber"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        var user = (sender as Button)?.CommandParameter as ExternalNumber
            ?? (sender as Button)?.BindingContext as ExternalNumber;

        if (user == null)
        {
            return;
        }

        bool confirm = await DisplayAlertAsync(
            "UWAGA",
            $"Czy na pewno usunąć uczestnika {user.FullNameDisplay} ({user.PhoneNumber})?",
            "USUŃ",
            "Anuluj");
        if (confirm)
        {
            await _adminService.DeleteExternalNumber(user.Id, RosaryId);
            LoadNumbers();
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku edycji przy wybranym numerze zewnętrznym, odblokowując pola edycyjne tego wiersza.
    /// </summary>
    /// <param name="sender">Przycisk edycji zawierający w <c>CommandParameter</c> edytowany wpis <see cref="ExternalNumber"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void OnEditClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is ExternalNumber user)
        {
            user.IsEditing = true;
        }
    }

    /// <summary>
    /// Anuluje edycję wybranego wiersza i przywraca jego pierwotne wartości z serwera.
    /// </summary>
    /// <param name="sender">Przycisk anulowania edycji.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void OnCancelEditClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is ExternalNumber user)
        {
            user.IsEditing = false;
            LoadNumbers();
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku zapisu zmodyfikowanych danych członka zewnętrznego.
    /// Waliduje numer telefonu, po potwierdzeniu wysyła zmiany do API, wyłącza tryb edycji i przeładowuje listę.
    /// </summary>
    /// <param name="sender">Przycisk zapisu zawierający w <c>CommandParameter</c> zmieniony obiekt <see cref="ExternalNumber"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnSaveClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not ExternalNumber user)
        {
            return;
        }

        if (!ValidatePhoneNumber(user.PhoneNumber))
        {
            await DisplayAlertAsync("Niepoprawny numer", "Podaj poprawny 9-cyfrowy numer telefonu (opcjonalnie z prefiksem +48).", "OK");
            return;
        }

        bool confirm = await DisplayAlertAsync(
            "Potwierdzenie",
            $"Czy na pewno zapisać zmiany dla uczestnika {user.FullNameDisplay}?",
            "Tak",
            "Anuluj");

        if (confirm)
        {
            bool isSuccess = await _adminService.UpdateExternalMember(
                user.Id,
                user.Name?.Trim(),
                user.Surname?.Trim(),
                user.PhoneNumber.Trim());
            if (isSuccess)
            {
                await DisplayAlertAsync("Zapisano", "Pomyślnie zmieniono dane uczestnika.", "OK");
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Wystąpił błąd podczas zapisywania zmian.", "OK");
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
    /// <param name="sender">Kontrolka odnośnika wywołująca otwarcie strony polityki prywatności.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia.</param>
    private async void OpenPrywatnoscClicked(object sender, EventArgs e)
    {
        await Launcher.Default.OpenAsync("https://info.rosaryapi.pl/#prywatnosc");
    }

    /// <summary>
    /// Obsługuje zatwierdzenie formularza rejestracji nowego numeru zewnętrznego w bieżącej róży różańcowej.
    /// Waliduje wypełnienie pól, zaznaczenie zgody i format telefonu, pobiera publiczny adres IP do rejestru zgód, a po pomyślnym zapisie czyści formularz i odświeża listę na miejscu.
    /// </summary>
    /// <param name="sender">Przycisk zatwierdzający formularz dodawania nowego członka zewnętrznego.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void RegisterClicked(object sender, EventArgs e)
    {
        string name = NameEntry.Text?.Trim() ?? string.Empty;
        string surname = SurnameEntry.Text?.Trim() ?? string.Empty;
        string phone = PhoneEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(surname) || string.IsNullOrEmpty(phone))
        {
            await DisplayAlertAsync("Błąd", "Każde pole musi zostać wypełnione.", "OK");
            return;
        }

        if (!AcceptTermsCheckBox.IsChecked)
        {
            await DisplayAlertAsync("Błąd", "Dodanie numeru wymaga potwierdzenia zgody.", "OK");
            return;
        }

        if (!ValidatePhoneNumber(phone))
        {
            await DisplayAlertAsync("Błąd", "Podaj poprawny numer telefonu (9 cyfr, opcjonalnie z +48).", "OK");
            return;
        }

        string publicIp;
        try
        {
            using var client = new HttpClient();
            publicIp = (await client.GetStringAsync("https://api.ipify.org")).Trim();
        }
        catch
        {
            await DisplayAlertAsync("Błąd", "Nie udało się pobrać adresu IP potrzebnego do rejestru zgód.", "OK");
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
            await DisplayAlertAsync("Sukces", "Numer został dodany do listy SMS.", "OK");
            NameEntry.Text = string.Empty;
            SurnameEntry.Text = string.Empty;
            PhoneEntry.Text = string.Empty;
            AcceptTermsCheckBox.IsChecked = false;
            newNumber.IsVisible = false;
            FabButton.Text = "+";
            LoadNumbers();
        }
        else
        {
            await DisplayAlertAsync("Błąd", "Dodanie numeru nie powiodło się.", "OK");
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
        newNumber.IsVisible = !newNumber.IsVisible;
        FabButton.Text = newNumber.IsVisible ? "×" : "+";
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
        return Regex.IsMatch(phone, @"^(\+48)?\d{9}$");
    }
}
