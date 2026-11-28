using MauiApp1.Models;
using MauiApp1.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Strona głównego panelu administracyjnego udostępniająca kafelki nawigacyjne do zarządzania systemem.
/// Pozwala uprawnionym użytkownikom (administratorom, zelatorom głównym oraz zelatorom) zarządzać różami, parafiami, rozważaniami, uprawnieniami kont, numerami zewnętrznymi, zgodami oraz zgłoszeniami błędów.
/// Zakres widocznych na ekranie modułów jest dynamicznie dostosowywany na podstawie roli odczytanej z tokenu JWT.
/// </summary>
public partial class AdminPage : ContentPage
{
    private int UserRole { get; set; }
    private int UserId { get; set; }
    private readonly AuthService _authService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="AdminPage"/> wraz z powiązanymi kontrolkami interfejsu XAML.
    /// Zapisuje referencję do serwisu uwierzytelniania używanego do odczytu tokenu sesji użytkownika.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania przechowujący aktualny token JWT zalogowanego użytkownika.</param>
    public AdminPage(AuthService authService)
    {
        _authService = authService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy każdym wyświetleniu strony panelu administracyjnego.
    /// Dekoduje token JWT bieżącego użytkownika i ukrywa kafelki funkcji niedostępnych dla roli zelatora głównego (rola 1) lub zelatora róży (rola 2).
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();

        DecodeToken();
        if (UserRole == 1)
        {
            ParishAdd.IsVisible = false;
            Agrements.IsVisible = false;
            MeditationsAdd.IsVisible = false;
            ErrorReports.IsVisible = false;
        }

        if (UserRole == 2)
        {
            RosaryAdd.IsVisible = false;
            ParishAdd.IsVisible = false;
            Agrements.IsVisible = false;
            MeditationsAdd.IsVisible = false;
            ErrorReports.IsVisible = false;
        }
    }

    /// <summary>
    /// Odczytuje i parsuje token JWT przechowywany w serwisie uwierzytelniania.
    /// Wyodrębnia z oświadczeń (claims) identyfikator użytkownika oraz jego rolę systemową, zapisując je we właściwościach strony na potrzeby autoryzacji widoku i przekazywania parametrów nawigacji.
    /// </summary>
    private async void DecodeToken()
    {
        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);
        var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        string userRole = roleClaim?.Value ?? "4";
        UserRole = int.Parse(userRole);
        var IdClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
        int.TryParse(IdClaim.Value, out int Id);
        UserId = Id;
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka zarządzania różami różańcowymi w panelu administracyjnym.
    /// Przekierowuje użytkownika za pomocą nawigacji Shell do trasy <c>AdminRosaries</c> z listą przypisanych róż.
    /// </summary>
    /// <param name="sender">Obiekt kontrolki kafelka, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia zawierające dane gestu.</param>
    private async void RosaryMenagement_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("AdminRosaries");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka tworzenia nowej róży różańcowej.
    /// Buduje słownik parametrów nawigacyjnych z rolą oraz identyfikatorem zalogowanego użytkownika i otwiera stronę <c>RosaryAdd</c>.
    /// </summary>
    /// <param name="sender">Obiekt kontrolki kafelka, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia zawierające dane gestu.</param>
    private async void RosaryAdd_Tapped(object sender, TappedEventArgs e)
    {
        var navigationParameter = new Dictionary<string, object>
        {
            { "UserRole", UserRole },
            { "UserId", UserId }
        };
        await Shell.Current.GoToAsync("RosaryAdd", navigationParameter);
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka edycji i dodawania rozważań różańcowych.
    /// Nawiguje użytkownika do widoku <c>MeditationAdd</c>, w którym dostępny jest edytor HTML treści rozważań.
    /// </summary>
    /// <param name="sender">Obiekt kontrolki kafelka, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia zawierające dane gestu.</param>
    private async void MeditationAdd_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("MeditationAdd");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka dodawania nowej parafii.
    /// Przekierowuje administratora do strony <c>ParishAdd</c> umożliwiającej rejestrację parafii i wybór zelatora głównego.
    /// </summary>
    /// <param name="sender">Obiekt kontrolki kafelka, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia zawierające dane gestu.</param>
    private async void ParishAdd_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("ParishAdd");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka zmiany uprawnień użytkowników.
    /// Przekazuje bieżącą rolę zalogowanego administratora jako parametr zapytania i nawiguje do strony <c>ChangeUserPrivilagies</c>.
    /// </summary>
    /// <param name="sender">Obiekt kontrolki kafelka, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia zawierające dane gestu.</param>
    private async void ChangePrivilagies_Tapped(object sender, TappedEventArgs e)
    {
        var navigationParameter = new Dictionary<string, object>
        {
            { "UserRole", UserRole }
        };
        await Shell.Current.GoToAsync("ChangeUserPrivilagies", navigationParameter);
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka zarządzania zewnętrznymi numerami telefonów.
    /// Nawiguje użytkownika do strony <c>ExternalNumbers</c>, pozwalającej wybrać różę do edycji członków spoza aplikacji.
    /// </summary>
    /// <param name="sender">Obiekt kontrolki kafelka, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia zawierające dane gestu.</param>
    private async void ExternalNumbers_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("ExternalNumbers");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka rejestru zgód użytkowników.
    /// Otwiera widok <c>AgreementsMenagement</c> prezentujący historię zaakceptowanych regulaminów i polityki prywatności.
    /// </summary>
    /// <param name="sender">Obiekt kontrolki kafelka, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia zawierające dane gestu.</param>
    private async void Agrements_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("AgreementsMenagement");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka zgłoszeń błędów przesłanych przez użytkowników aplikacji.
    /// Przekierowuje administratora do strony <c>ErrorManagement</c> w celu przeglądania i aktualizacji statusów zgłoszeń.
    /// </summary>
    /// <param name="sender">Obiekt kontrolki kafelka, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia zawierające dane gestu.</param>
    private async void ErrorReports_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("ErrorManagement");
    }
}
