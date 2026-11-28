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
    /// Zachowuje referencję do serwisu róż różańcowych wykorzystywanego do pobrania nazwy grupy.
    /// </summary>
    /// <param name="rosaryService">Serwis komunikacji z API udostępniający dane róży różańcowej.</param>
    public MyRosaryPage(RosaryService rosaryService)
    {
        InitializeComponent();
        _rosaryService = rosaryService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie wyświetlenia strony róży różańcowej.
    /// Pobiera z API i parsuje nazwę róży na podstawie <see cref="RosaryId"/>, a także ustawia treść etykiety przycisku wiadomości zależnie od uprawnień roli użytkownika.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        var response = await _rosaryService.GetNameAsync(int.Parse(RosaryId));
        var data = JObject.Parse(response);
        string name = data["name"].ToString();
        rosaryName.Text = name;

        if (UserRole < 3)
        {
            MessagesLabel.Text = "Wyślij wiadomość do róży";
        }
        else
        {
            MessagesLabel.Text = "Zobacz wiadomości";
        }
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
