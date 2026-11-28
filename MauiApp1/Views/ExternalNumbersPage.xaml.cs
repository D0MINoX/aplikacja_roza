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

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ExternalNumbersPage"/> oraz jej elementy wizualne z pliku XAML.
    /// Zapisuje wstrzyknięte serwisy uwierzytelniania i róż różańcowych oraz uruchamia ładowanie kafelków róż na ekran.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania udostępniający token JWT zalogowanego użytkownika.</param>
    /// <param name="rosaryService">Serwis komunikacji z API pobierający róże przypisane do użytkownika.</param>
    public ExternalNumbersPage(AuthService authService, RosaryService rosaryService)
    {
        InitializeComponent();
        _authService = authService;
        _rosaryService = rosaryService;
        RosariesShow();
    }

    /// <summary>
    /// Wyodrębnia identyfikator użytkownika z tokenu JWT i pobiera z serwera listę zarządzanych przez niego róż różańcowych.
    /// Na głównym wątku interfejsu użytkownika czyści kontener <c>RosariesContainer</c> i dodaje kafelki poszczególnych róż.
    /// </summary>
    private async void RosariesShow()
    {
        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);
        var IdClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
        if (IdClaim != null && int.TryParse(IdClaim.Value, out int Id))
        {
            List<RosaryInfo> rosaryInfos = await _rosaryService.GetUserRosariesAsync(Id);
            MainThread.BeginInvokeOnMainThread(() =>
            {
                RosariesContainer.Children.Clear();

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
