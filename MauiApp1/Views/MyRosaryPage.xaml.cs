using MauiApp1.Services;
using Newtonsoft.Json.Linq;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1;

/// <summary>
/// Strona prezentująca widok grupy różańcowej, do której należy lub którą zarządza zalogowany użytkownik.
/// Wyświetla pobraną z serwera nazwę róży oraz udostępnia przejście do tablicy wiadomości z etykietą dopasowaną do roli użytkownika.
/// </summary>
[QueryProperty(nameof(RosaryId), "RosaryId"), QueryProperty(nameof(UserRole), "UserRole")]
public partial class MyRosaryPage : ContentPage
{
    public readonly RosaryService _rosaryService;
    private readonly AuthService _authService;
    private string _rosaryId;

    public int UserRole { get; set; }

    public string RosaryId
    {
        get => _rosaryId;
        set
        {
            _rosaryId = value;
        }
    }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="MyRosaryPage"/> oraz ładuje układ kontrolek z pliku XAML.
    /// Zachowuje referencje do serwisów róż różańcowych oraz uwierzytelniania wykorzystywanych do pobrania nazwy grupy i sprawdzenia uprawnień wysyłki wiadomości.
    /// </summary>
    /// <param name="rosaryService">Serwis komunikacji z API udostępniający dane róży różańcowej.</param>
    /// <param name="authService">Serwis uwierzytelniania sprawdzający uprawnienia użytkownika do publikowania ogłoszeń.</param>
    public MyRosaryPage(RosaryService rosaryService, AuthService authService)
    {
        InitializeComponent();
        _rosaryService = rosaryService;
        _authService = authService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie wyświetlenia strony róży różańcowej.
    /// Bezpiecznie pobiera i parsuje nazwę róży na podstawie <see cref="RosaryId"/> oraz ustawia treść etykiety przycisku wiadomości zgodnie z uprawnieniami do wysyłania ogłoszeń.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (int.TryParse(RosaryId, out int parsedRosaryId))
        {
            var response = await _rosaryService.GetNameAsync(parsedRosaryId);
            try
            {
                var data = JObject.Parse(response);
                rosaryName.Text = data["name"]?.ToString() ?? "Moja róża";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd odczytu nazwy róży: {ex.Message}");
                rosaryName.Text = "Moja róża";
            }
        }
        else
        {
            rosaryName.Text = "Moja róża";
        }

        bool canSendMessages = await _authService.CanUserSendSmsAsync();
        MessagesLabel.Text = canSendMessages
            ? "Wyślij wiadomość do róży"
            : "Zobacz wiadomości";
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka wiadomości na stronie grupy różańcowej.
    /// Przekazuje identyfikator bieżącej róży w słowniku parametrów i otwiera stronę <c>Messages</c>.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka wiadomości wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void Messages_Tapped(object sender, TappedEventArgs e)
    {
        var navigationParameter = new Dictionary<string, object> { { "RosaryId", RosaryId } };
        await Shell.Current.GoToAsync("Messages", navigationParameter);
    }
}
