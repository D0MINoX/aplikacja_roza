using MauiApp1.Models;
using MauiApp1.Services;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MauiApp1.Views;

/// <summary>
/// Strona administracyjna umożliwiająca przeglądanie kont użytkowników oraz modyfikację ich ról i uprawnień do wysyłania wiadomości SMS.
/// Pozwala również na trwałe usuwanie kont użytkowników i automatycznie dopasowuje układ listy do ekranów telefonów lub urządzeń stacjonarnych.
/// </summary>
[QueryProperty(nameof(UserRole), "UserRole")]
public partial class ChangeUserPrivilagiesPage : ContentPage
{
    private readonly AdminService _adminService;
    private List<AdminUserView> _allUsers = new();

    public int UserRole { get; set; }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ChangeUserPrivilagiesPage"/> oraz komponenty widoku XAML.
    /// Zapisuje serwis administracyjny i na urządzeniach mobilnych przełącza szablon elementów listy na wariant dopasowany do telefonu.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny obsługujący pobieranie użytkowników, zmianę uprawnień oraz usuwanie kont.</param>
    public ChangeUserPrivilagiesPage(AdminService adminService)
    {
        _adminService = adminService;
        InitializeComponent();
        if (DeviceInfo.Idiom == DeviceIdiom.Phone)
        {
            UsersList.ItemTemplate = (DataTemplate)Resources["PhoneUserTemplate"];
        }
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony zarządzania uprawnieniami.
    /// Uruchamia pobranie z serwera aktualnej listy użytkowników dostępnych dla roli zalogowanego administratora.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        LoadUsers();
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę użytkowników z uwzględnieniem poziomu uprawnień zalogowanego użytkownika
    /// i nakłada aktualnie wpisany filtr wyszukiwania na kontrolkę <c>UsersList</c>.
    /// </summary>
    private async void LoadUsers()
    {
        var result = await _adminService.UsersPrivilagiesShow(UserRole);

        if (result.isSuccess && result.Data != null)
        {
            bool canDelete = UserRole == 0;
            foreach (var item in result.Data)
            {
                item.CanDeleteUser = canDelete;
            }
            _allUsers = result.Data;
            ApplyUserFilter(UserSearchBar?.Text);
        }
        else
        {
            await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
            _allUsers = new List<AdminUserView>();
            UsersList.ItemsSource = null;
        }
    }

    /// <summary>
    /// Reaguje na zmianę tekstu w polu wyszukiwania użytkowników i na bieżąco filtruje wyświetlaną listę kont.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="SearchBar"/> wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zawierające nowy tekst zapytania wyszukiwania.</param>
    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        ApplyUserFilter(e.NewTextValue);
    }

    /// <summary>
    /// Filtruje pełną listę użytkowników po imieniu, nazwisku, adresie e-mail/telefonie lub identyfikatorze ID i aktualizuje źródło kontrolki <c>UsersList</c>.
    /// </summary>
    /// <param name="query">Wpisana przez administratora fraza wyszukiwania.</param>
    private void ApplyUserFilter(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            UsersList.ItemsSource = _allUsers;
            return;
        }

        string needle = query.Trim();
        UsersList.ItemsSource = _allUsers
            .Where(u =>
                (u.UserName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (u.UserSurname?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (u.UserEmail?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (u.ParishName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (u.RosaryName?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || u.UserId.ToString().Contains(needle, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku edycji przy wybranym wierszu użytkownika na liście.
    /// Filtruje dostępne do nadania role tak, aby nie przekraczały uprawnień aktualnie zalogowanego administratora, i przełącza wiersz w tryb edycji.
    /// </summary>
    /// <param name="sender">Przycisk edycji zawierający w <c>CommandParameter</c> obiekt edytowanego użytkownika.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void OnEditClicked(object sender, EventArgs e)
    {
        var user = (sender as Button).CommandParameter as AdminUserView;
        var allRoles = new List<RoleOption>
        {
            new RoleOption { Id = 0, Name = "Admin" },
            new RoleOption { Id = 1, Name = "Zelator główny" },
            new RoleOption { Id = 2, Name = "Zelator" },
            new RoleOption { Id = 3, Name = "Członek róży" }
        };
        user.AvailableRoles = this.UserRole == 0
            ? allRoles
            : allRoles.Where(r => r.Id > this.UserRole).ToList();
        user.SelectedRoleObject = user.AvailableRoles.FirstOrDefault(r => r.Id == user.UserRole);
        user.IsEditing = true;
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku zapisu zmodyfikowanych uprawnień wybranego użytkownika.
    /// Wyświetla okno potwierdzenia, a po akceptacji wysyła nową rolę oraz flagę uprawnień SMS do API, zamyka tryb edycji i odświeża listę.
    /// </summary>
    /// <param name="sender">Przycisk zapisu przechowujący w <c>CommandParameter</c> model modyfikowanego użytkownika.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnSaveClicked(object sender, EventArgs e)
    {
        var user = (sender as Button).CommandParameter as AdminUserView;

        bool confirm = await DisplayAlertAsync(
            "Potwierdzenie",
            $"Czy na pewno zapisać zmiany dla użytkownika {user.UserName}?",
            "Tak",
            "Anuluj");

        if (confirm)
        {
            bool isSuccess = await _adminService.UpdateUserPermissions(
                user.UserId,
                user.UserRole,
                user.UserCanSendSMS);
            if (isSuccess)
            {
                await DisplayAlertAsync("INFO", "Pomyślnie zmieniono rolę użytkownika", "OK");
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Wystąpił błąd przy zmianie roli", "OK");
            }

            user.IsEditing = false;
            LoadUsers();
        }
        else
        {
            user.IsEditing = false;
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku usunięcia konta wybranego użytkownika.
    /// Przed trwałym usunięciem konta wymaga wyraźnego potwierdzenia przez administratora, a po wykonaniu odświeża listę użytkowników.
    /// </summary>
    /// <param name="sender">Przycisk usuwania zawierający w <c>CommandParameter</c> dane wybranego użytkownika.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        if ((sender as Button)?.CommandParameter is not AdminUserView user)
        {
            return;
        }

        bool confirm = await DisplayAlertAsync(
            "Potwierdź trwałe usunięcie",
            $"Czy na pewno chcesz trwale usunąć konto użytkownika {user.UserName} {user.UserSurname} ({user.UserEmail})?\nTej operacji nie można cofnąć.",
            "USUŃ KONTO",
            "Anuluj");

        if (!confirm)
        {
            return;
        }

        var result = await _adminService.deleteUser(user.UserId);

        if (result.isSuccess)
        {
            await DisplayAlertAsync("Usunięto", "Konto użytkownika zostało usunięte.", "OK");
            LoadUsers();
        }
        else
        {
            await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
        }
    }
}
