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
    /// Pobiera z serwisu administracyjnego listę użytkowników z uwzględnieniem poziomu uprawnień zalogowanego użytkownika.
    /// W razie powodzenia przypisuje dane do kontrolki <c>UsersList</c>, natomiast przy błędzie wyświetla alert i czyści listę.
    /// </summary>
    private async void LoadUsers()
    {
        var result = await _adminService.UsersPrivilagiesShow(UserRole);

        if (result.isSuccess)
        {
            UsersList.ItemsSource = result.Data;
        }
        else
        {
            await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
            UsersList.ItemsSource = null;
        }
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
            new RoleOption { Id = 3, Name = "Członek róży" },
            new RoleOption { Id = 4, Name = "Brak" }
        };
        user.AvailableRoles = allRoles
            .Where(r => r.Id >= this.UserRole)
            .ToList();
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
    /// Wywołuje metodę usuwania w serwisie administracyjnym i po pomyślnym wykonaniu odświeża listę użytkowników lub wyświetla komunikat błędu.
    /// </summary>
    /// <param name="sender">Przycisk usuwania zawierający w <c>CommandParameter</c> dane wybranego użytkownika.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnDeleteClicked(object sender, EventArgs e)
    {
        var user = (sender as Button).CommandParameter as AdminUserView;
        var result = await _adminService.deleteUser(user.UserId);

        if (result.isSuccess)
        {
            LoadUsers();
        }
        else
        {
            await DisplayAlertAsync("Błąd", result.ErrorMessage, "OK");
        }
    }
}
