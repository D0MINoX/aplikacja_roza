using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona administracyjna udostępniająca opcje zarządzania konkretną, wybraną wcześniej różą różańcową.
/// Pozwala zelatorowi lub administratorowi przejść do weryfikacji próśb o dołączenie oraz zarządzania listą członków róży.
/// </summary>
[QueryProperty(nameof(RosaryId), "RosaryId")]
public partial class RosaryMenagementPage : ContentPage
{
    private readonly AdminService _adminService;

    public int RosaryId { get; set; }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="RosaryMenagementPage"/> oraz powiązane kontrolki interfejsu XAML.
    /// Zachowuje referencję do serwisu administracyjnego wykorzystywanego w operacjach zarządzania różą.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny obsługujący operacje na różach i ich członkach.</param>
    public RosaryMenagementPage(AdminService adminService)
    {
        _adminService = adminService;
        InitializeComponent();
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka weryfikacji użytkowników należących lub kandydujących do róży.
    /// Przekazuje identyfikator bieżącej róży (<see cref="RosaryId"/>) w parametrach nawigacji i otwiera stronę <c>UserVerification</c>.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka weryfikacji członków wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void UserVerification_Tapped(object sender, TappedEventArgs e)
    {
        var navigationParameter = new Dictionary<string, object>
        {
            { "RosaryId", RosaryId }
        };
        await Shell.Current.GoToAsync("UserVerification", navigationParameter);
    }
}
