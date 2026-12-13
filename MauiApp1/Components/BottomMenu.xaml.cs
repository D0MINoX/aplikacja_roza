using MauiApp1.Models;
using MauiApp1.Services;
using MauiApp1.Views;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1;

/// <summary>
/// Komponent dolnego paska nawigacyjnego osadzany na głównych ekranach aplikacji.
/// Zapewnia szybki dostęp do strony głównej, pełnego różańca, ustawień oraz modułu róż różańcowych z uwzględnieniem autoryzacji JWT i roli użytkownika.
/// </summary>
public partial class BottomMenu : ContentView
{
    private readonly AuthService _authService;
    private readonly RosaryService _rosaryService;

    private static bool _isNavigating;

    /// <summary>
    /// Inicjalizuje widok dolnego menu nawigacyjnego oraz pobiera z kontenera zależności usługi uwierzytelniania i obsługi róż różańcowych.
    /// Umożliwia komponentowi weryfikację tokenu JWT użytkownika oraz sprawdzenie przypisanych grup modlitewnych przy nawigacji.
    /// </summary>
    public BottomMenu()
    {
        InitializeComponent();
        _authService = IPlatformApplication.Current.Services.GetRequiredService<AuthService>();
        _rosaryService = IPlatformApplication.Current.Services.GetRequiredService<RosaryService>();
    }

    /// <summary>
    /// Ustawia lokalnie kolory cienia oraz ikon dolnego menu bez modyfikowania globalnych zasobów aplikacji.
    /// </summary>
    /// <param name="secondary">Kolor cienia paska dolnego odpowiadający zasobowi <c>Secondary</c>.</param>
    /// <param name="tertiary">Kolor ikon nawigacyjnych odpowiadający zasobowi <c>Tertiary</c>.</param>
    public void ApplyLocalThemeColors(Color secondary, Color tertiary)
    {
        MenuBorder.Shadow = new Shadow
        {
            Brush = new SolidColorBrush(secondary),
            Offset = new Point(0, 0),
            Radius = 20,
            Opacity = 0.8f
        };
        Ref.BackgroundColor = tertiary;
    }

    /// <summary>
    /// Wykonuje bezpieczną nawigację w ramach <see cref="Shell"/>, pomijając przejście, jeśli użytkownik znajduje się już na docelowym typie strony.
    /// Opcjonalnie usuwa pośrednie strony ze stosu nawigacji przed przejściem oraz przekazuje słownik parametrów do widoku docelowego.
    /// </summary>
    /// <param name="route">Zarejestrowana nazwa trasy docelowej w systemie routingu <see cref="AppShell"/>.</param>
    /// <param name="pageType">Typ klasy strony docelowej służący do sprawdzenia, czy widok jest już aktualnie otwarty.</param>
    /// <param name="parameters">Opcjonalny słownik parametrów przekazywanych do strony docelowej podczas nawigacji.</param>
    /// <param name="animate">Określa, czy przejście do nowego widoku powinno zostać wykonane z animacją systemową.</param>
    /// <param name="clearStack">Określa, czy przed nawigacją należy wyczyścić dotychczasowy stos stron z wyjątkiem elementu głównego.</param>
    /// <returns>Zadanie asynchroniczne reprezentujące operację przejścia do wybranego widoku.</returns>
    private static async Task NavigateOnceAsync(string route, Type pageType, IDictionary<string, object>? parameters = null, bool animate = true, bool clearStack = false)
    {
        if (_isNavigating) return;
        if (Shell.Current.CurrentPage?.GetType() == pageType) return;

        _isNavigating = true;
        try
        {
            string target = clearStack ? $"//Home/{route}" : route;

            if (parameters == null)
                await Shell.Current.GoToAsync(target, animate);
            else
                await Shell.Current.GoToAsync(target, animate, parameters);
        }
        finally
        {
            _isNavigating = false;
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie ikony ekranu startowego na dolnym pasku nawigacji.
    /// Przenosi użytkownika bezpośrednio do głównej trasy <c>//Home</c> bez animacji przejścia.
    /// </summary>
    /// <param name="sender">Obiekt wizualny przycisku, który wywołał zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia zawierające szczegóły gestu dotknięcia.</param>
    private async void HomeButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("//Home", false);
    }

    /// <summary>
    /// Obsługuje dotknięcie ikony ustawień w dolnym menu nawigacyjnym.
    /// Otwiera stronę konfiguracji aplikacji <see cref="SettingsPage"/> przy jednoczesnym oczyszczeniu stosu nawigacji.
    /// </summary>
    /// <param name="sender">Obiekt wizualny przycisku ustawień będący źródłem zdarzenia.</param>
    /// <param name="e">Argumenty zdarzenia gestu dotknięcia.</param>
    private async void SettingsButton_Tapped(object sender, TappedEventArgs e)
    {
        await NavigateOnceAsync("Settings", typeof(SettingsPage), animate: false, clearStack: true);
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku sekcji róży różańcowej i kieruje użytkownika do właściwego widoku na podstawie stanu sesji i uprawnień z tokenu JWT.
    /// Niezalogowanych użytkowników przekierowuje do ekranu wymagającego logowania, administratorów, głównych zelatorów oraz osoby należące do wielu róż do listy róż,
    /// zwykłych członków do ich zatwierdzonej róży, a osoby oczekujące na weryfikację informuje o statusie zgłoszenia przed ewentualnym wyborem parafii.
    /// </summary>
    /// <param name="sender">Obiekt wizualny przycisku róży różańcowej, który został dotknięty.</param>
    /// <param name="e">Argumenty zdarzenia opisujące wykonany gest dotknięcia.</param>
    private async void RosaryButton_Tapped(object sender, TappedEventArgs e)
    {
        if (!await _authService.CheckAndSetTokenAsync())
        {
            await NavigateOnceAsync("LoginRequired", typeof(LoginRequiredPage));
            return;
        }
        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);

        var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        int userRole = int.TryParse(roleClaim?.Value, out int parsedRole) ? parsedRole : 5;

        if (userRole == 0 || userRole == 1)
        {
            await NavigateOnceAsync("MyRosariesList", typeof(MyRosariesListPage));
            return;
        }

        var idClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
        if (idClaim != null && int.TryParse(idClaim.Value, out int userId))
        {
            List<RosaryInfo> rosaryInfos = await _rosaryService.GetUserRosariesAsync(userId);
            if (rosaryInfos != null && rosaryInfos.Count == 1)
            {
                var navigationParameter = new Dictionary<string, object>
                {
                    { "RosaryId", rosaryInfos[0].Id.ToString() },
                    { "UserRole", userRole }
                };
                await NavigateOnceAsync("MyRosaryGroup", typeof(MyRosaryPage), navigationParameter);
                return;
            }

            if (rosaryInfos != null && rosaryInfos.Count > 1)
            {
                await NavigateOnceAsync("MyRosariesList", typeof(MyRosariesListPage));
                return;
            }

            List<RosaryInfo> pendingRosaries = await _rosaryService.GetPendingUserRosariesAsync(userId);
            if (pendingRosaries != null && pendingRosaries.Count > 0 && Shell.Current.CurrentPage != null)
            {
                string pendingNames = string.Join(", ", pendingRosaries.Select(r => r.Name));
                bool chooseAnother = await Shell.Current.CurrentPage.DisplayAlertAsync(
                    "Oczekiwanie na zatwierdzenie",
                    $"Twoje zgłoszenie o dostęp do komunikatów z róży ({pendingNames}) oczekuje na zatwierdzenie przez Zelatora.",
                    "Wybierz inną różę",
                    "OK");

                if (!chooseAnother)
                {
                    return;
                }
            }

            await NavigateOnceAsync("SelectParish", typeof(SelectParish), new Dictionary<string, object> { { "UserId", userId } });
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku pełnego różańca na dolnym pasku nawigacji.
    /// Przełącza widok na stronę <see cref="FullRosaryPage"/> umożliwiającą odmawianie całych części różańca i czyści poprzedni stos nawigacji.
    /// </summary>
    /// <param name="sender">Obiekt wizualny przycisku pełnego różańca, który wywołał zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia zawierające dane gestu dotknięcia.</param>
    private async void FullRosaryButton_Tapped(object sender, TappedEventArgs e)
    {
        await NavigateOnceAsync("FullRosary", typeof(FullRosaryPage), animate: false, clearStack: true);
    }
}
