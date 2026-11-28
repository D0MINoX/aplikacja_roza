using MauiApp1.Models;
using MauiApp1.Services;
using Microsoft.Maui.Controls.Shapes;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Strona wyboru róży różańcowej przeznaczona do przejścia do modułu zarządzania zewnętrznymi numerami telefonów.
/// Pobiera listę róż przypisanych do aktualnie zalogowanego administratora lub zelatora i prezentuje je w formie interaktywnych kafelków.
/// </summary>
public partial class ExternalNumbersPage : ContentPage
{
    private readonly AuthService _authService;
    private readonly RosaryService _rosaryService;
    private readonly ParishService _parishService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ExternalNumbersPage"/> oraz jej elementy wizualne z pliku XAML.
    /// Zapisuje wstrzyknięte serwisy uwierzytelniania, róż różańcowych i parafii wykorzystywane przy odświeżaniu listy róż.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania udostępniający token JWT zalogowanego użytkownika.</param>
    /// <param name="rosaryService">Serwis komunikacji z API pobierający róże różańcowe.</param>
    /// <param name="parishService">Serwis parafii służący do ustalenia parafii głównego zelatora.</param>
    public ExternalNumbersPage(AuthService authService, RosaryService rosaryService, ParishService parishService)
    {
        InitializeComponent();
        _authService = authService;
        _rosaryService = rosaryService;
        _parishService = parishService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy każdym wyświetleniu strony wyboru róży dla numerów zewnętrznych.
    /// Odświeża listę róż różańcowych zgodnie z zakresem uprawnień zalogowanego użytkownika.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        RosariesShow();
    }

    /// <summary>
    /// Wyodrębnia identyfikator i rolę użytkownika z tokenu JWT, pobiera z serwera listę zarządzanych przez niego róż różańcowych
    /// (wszystkie róże dla administratora, róże parafialne dla głównego zelatora, przypisane róże dla zelatora) i wypełnia kontener <c>RosariesContainer</c>.
    /// </summary>
    private async void RosariesShow()
    {
        if (string.IsNullOrEmpty(_authService.Token))
        {
            return;
        }

        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);
        var idClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
        var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        int userRole = int.TryParse(roleClaim?.Value, out int parsedRole) ? parsedRole : 4;

        if (idClaim != null && int.TryParse(idClaim.Value, out int userId))
        {
            List<RosaryInfo> rosaryInfos = new List<RosaryInfo>();
            if (userRole == 0)
            {
                rosaryInfos = await _rosaryService.GetAllRosariesAsync();
            }
            else if (userRole == 1)
            {
                var parish = await _parishService.GetUserParish(userId);
                if (parish.isSuccess && parish.Data != null && parish.Data.Id > 0)
                {
                    rosaryInfos = await _rosaryService.GetAvailableRosariesAsync(parish.Data.Id);
                }
            }
            else
            {
                rosaryInfos = await _rosaryService.GetUserRosariesAsync(userId);
            }

            MainThread.BeginInvokeOnMainThread(() =>
            {
                RosariesContainer.Children.Clear();

                if (rosaryInfos == null || rosaryInfos.Count == 0)
                {
                    RosariesContainer.Children.Add(new Label
                    {
                        Text = "Brak róż różańcowych w Twoim zakresie zarządzania.",
                        HorizontalTextAlignment = TextAlignment.Center,
                        Margin = new Thickness(20, 30),
                        TextColor = (Color)Application.Current.Resources["FadedText"]
                    });
                    return;
                }

                foreach (var rosary in rosaryInfos)
                {
                    try
                    {
                        var border = CreateRosaryCard(rosary.Name, rosary.Id);
                        RosariesContainer.Children.Add(border);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Błąd tworzenia kafelka: {ex.Message}");
                    }
                }
            });
        }
    }

    /// <summary>
    /// Tworzy wizualny kafelek pojedynczej róży różańcowej z wykorzystaniem kolorów bieżącego motywu aplikacji.
    /// Rejestruje gest dotknięcia otwierający stronę <c>ExternalNumbersMenagement</c> z przekazanym identyfikatorem wybranej róży.
    /// </summary>
    /// <param name="rosary">Nazwa róży różańcowej wyświetlana na etykiecie wewnątrz kafelka.</param>
    /// <param name="rosaryId">Identyfikator róży przekazywany w parametrach nawigacji do widoku numerów zewnętrznych.</param>
    /// <returns>Skonfigurowana kontrolka <see cref="Border"/> reprezentująca kafelek wyboru róży.</returns>
    private Border CreateRosaryCard(string rosary, int rosaryId)
    {
        var colorPrimary = (Color)Application.Current.Resources["Primary"];
        var colorMenu = (Color)Application.Current.Resources["Secondary"];
        var colorOutline = (Color)Application.Current.Resources["Accent"];
        var colorText = (Color)Application.Current.Resources["Text"];

        var border = new Border
        {
            Padding = new Thickness(15),
            BackgroundColor = colorPrimary,
            Stroke = colorOutline,
            StrokeThickness = 2,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            Margin = new Thickness(0, 5)
        };
        border.BackgroundColor = colorMenu;

        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (s, e) =>
        {
            var navigationParameter = new Dictionary<string, object>
            {
                { "RosaryId", rosaryId }
            };
            await Shell.Current.GoToAsync("ExternalNumbersMenagement", navigationParameter);
        };
        border.GestureRecognizers.Add(tapGesture);

        var label = new Label
        {
            Text = rosary,
            TextColor = colorText,
            FontAttributes = FontAttributes.Bold,
            FontSize = 18
        };
        border.Content = label;

        return border;
    }
}
