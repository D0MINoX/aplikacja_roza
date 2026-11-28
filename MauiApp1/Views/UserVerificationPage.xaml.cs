using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona administracyjna umożliwiająca zelatorowi lub administratorowi zarządzanie listą członków wskazanej róży różańcowej.
/// Udostępnia wyszukiwarkę, responsywny układ kart/tabeli, wyraźne oznaczenie osób oczekujących na akceptację oraz przyciski zatwierdzania i usuwania.
/// </summary>
[QueryProperty(nameof(RosaryId), "RosaryId")]
public partial class UserVerificationPage : ContentPage
{
    private const double DesktopBreakpointWidth = 720;

    private readonly AdminService _adminService;
    private List<AdminUserView> _allMembers = new();
    private bool? _isDesktopLayout;

    public int RosaryId { get; set; }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="UserVerificationPage"/> oraz ładuje definicję kontrolek z pliku XAML.
    /// Zapisuje referencję do serwisu administracyjnego wykorzystywanego do weryfikacji i usuwania członków róży.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny komunikujący się z API w zakresie członków róży.</param>
    public UserVerificationPage(AdminService adminService)
    {
        _adminService = adminService;
        InitializeComponent();
        ApplyResponsiveTemplate(DeviceInfo.Current.Idiom == DeviceIdiom.Desktop);
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie wyświetlenia strony weryfikacji członków.
    /// Jeżeli przekazano prawidłowy identyfikator róży (<see cref="RosaryId"/>), pobiera z serwera listę przypisanych do niej użytkowników.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();

        if (RosaryId != 0)
        {
            LoadUsers(RosaryId);
        }
    }

    /// <summary>
    /// Dostosowuje układ listy (karty mobilne vs tabela desktopowa) przy zmianie szerokości okna.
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
    /// <param name="isDesktop">Określa, czy zastosować układ tabelaryczny.</param>
    private void ApplyResponsiveTemplate(bool isDesktop)
    {
        if (_isDesktopLayout == isDesktop)
        {
            return;
        }

        _isDesktopLayout = isDesktop;
        DesktopHeader.IsVisible = isDesktop;
        UsersList.ItemTemplate = (DataTemplate)Resources[isDesktop ? "DesktopMemberTemplate" : "CompactMemberTemplate"];
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku weryfikacji oczekującego kandydata do róży różańcowej.
    /// Wyświetla okno potwierdzenia, a po akceptacji zatwierdza członkostwo użytkownika na serwerze i odświeża listę członków.
    /// </summary>
    /// <param name="sender">Przycisk weryfikacji powiązany z obiektem <see cref="AdminUserView"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnVerifyClicked(object sender, EventArgs e)
    {
        var user = (sender as Button)?.CommandParameter as AdminUserView
            ?? (sender as Button)?.BindingContext as AdminUserView;

        if (user == null)
        {
            return;
        }

        var confirm = await DisplayAlertAsync("Weryfikacja", $"Czy chcesz zatwierdzić {user.FullNameDisplay} w tej róży?", "Tak", "Nie");
        if (confirm)
        {
            await _adminService.VerifyUser(user.UserId, RosaryId);
            LoadUsers(RosaryId);
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku usunięcia wybranego użytkownika ze składu róży różańcowej.
    /// Po uzyskaniu potwierdzenia w oknie ostrzegawczym wywołuje usunięcie członka z róży w API i przeładowuje widok listy.
    /// </summary>
    /// <param name="sender">Przycisk usuwania powiązany z obiektem <see cref="AdminUserView"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        var user = (sender as Button)?.CommandParameter as AdminUserView
            ?? (sender as Button)?.BindingContext as AdminUserView;

        if (user == null)
        {
            return;
        }

        bool confirm = await DisplayAlertAsync("UWAGA", $"Czy na pewno usunąć {user.FullNameDisplay} z tej róży?", "USUŃ", "Anuluj");
        if (confirm)
        {
            await _adminService.DeleteUser(user.UserId, RosaryId);
            LoadUsers(RosaryId);
        }
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę członków oraz kandydatów dla róży o podanym identyfikatorze,
    /// sortując oczekujące zgłoszenia na samą górę listy.
    /// </summary>
    /// <param name="id">Identyfikator róży różańcowej, której członkowie mają zostać wczytani.</param>
    private async void LoadUsers(int id)
    {
        var result = await _adminService.AdminUsers(id);

        if (result.isSuccess && result.Data != null)
        {
            _allMembers = result.Data
                .OrderBy(u => u.IsAuthorized)
                .ThenBy(u => u.UserSurname)
                .ThenBy(u => u.UserName)
                .ToList();
            ApplyFilter(MemberSearchBar?.Text);
        }
        else
        {
            _allMembers = new List<AdminUserView>();
            ApplyFilter(null);
        }
    }

    /// <summary>
    /// Reaguje na zmianę tekstu w wyszukiwarce członków róży i filtruje wyświetlaną listę.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="SearchBar"/> wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia zmiany tekstu.</param>
    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyFilter(e.NewTextValue);
    }

    /// <summary>
    /// Filtruje listę członków po imieniu, nazwisku lub statusie oraz aktualizuje plakietkę podsumowania.
    /// </summary>
    /// <param name="query">Wpisana przez zelatora fraza wyszukiwania.</param>
    private void ApplyFilter(string? query)
    {
        List<AdminUserView> filtered;
        if (string.IsNullOrWhiteSpace(query))
        {
            filtered = _allMembers;
        }
        else
        {
            string needle = query.Trim();
            filtered = _allMembers
                .Where(u =>
                    u.FullNameDisplay.Contains(needle, StringComparison.OrdinalIgnoreCase)
                    || u.VerificationStatusText.Contains(needle, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        UsersList.ItemsSource = filtered;
        int pendingCount = _allMembers.Count(u => !u.IsAuthorized);
        SummaryBadgeLabel.Text = pendingCount > 0
            ? $"Razem: {_allMembers.Count} • Oczekuje: {pendingCount}"
            : $"Członkowie: {_allMembers.Count}";
    }
}
