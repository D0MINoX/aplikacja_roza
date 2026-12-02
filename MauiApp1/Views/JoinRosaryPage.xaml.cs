using MauiApp1.Models;
using Microsoft.Maui.Controls.Shapes;

namespace MauiApp1;

/// <summary>
/// Strona umożliwiająca zalogowanemu użytkownikowi wybór róży różańcowej działającej w obrębie wskazanej parafii.
/// Pozwala zaznaczyć jedną z dostępnych róż na liście i wysłać zgłoszenie o przyjęcie oczekujące na akceptację zelatora lub zmienić wybraną parafię.
/// </summary>
[QueryProperty(nameof(UserId), "UserId"), QueryProperty(nameof(Parish), "Parish")]
public partial class JoinRosaryPage : ContentPage
{
    private readonly RosaryService _rosaryService;
    public int UserId { get; set; }
    public int Parish { get; set; }
    private int _selectedRosaryId = -1;
    private string _selectedRosaryName = string.Empty;
    private bool _isJoining = false;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="JoinRosaryPage"/> oraz ładuje elementy interfejsu z pliku XAML.
    /// Zapisuje referencję do serwisu róż różańcowych wykorzystywanego do pobierania dostępnych grup i wysyłania prośby o dołączenie.
    /// </summary>
    /// <param name="rosaryService">Serwis obsługujący komunikację z API w zakresie róż różańcowych.</param>
    public JoinRosaryPage(RosaryService rosaryService)
    {
        InitializeComponent();
        _rosaryService = rosaryService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony wyboru róży na ekranie.
    /// Resetuje bieżące zaznaczenie i uruchamia pobranie oraz wyrenderowanie listy róż przypisanych do wybranej parafii (<see cref="Parish"/>).
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        _selectedRosaryId = -1;
        _selectedRosaryName = string.Empty;
        RosariesShow();
    }

    /// <summary>
    /// Pobiera z serwera listę róż różańcowych działających w bieżącej parafii użytkownika wraz z ich zapełnieniem i statusem zgłoszenia.
    /// W głównym wątku UI grupowo aktualizuje kontener <c>RosariesContainer</c>, wyświetlając interaktywne kafelki wyboru lub komunikat o braku róż w parafii.
    /// </summary>
    private async void RosariesShow()
    {
        List<RosaryInfo> rosaryInfos = await _rosaryService.GetAvailableRosariesAsync(Parish);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            RosariesContainer.BatchBegin();
            try
            {
                RosariesContainer.Children.Clear();
                if (rosaryInfos == null || rosaryInfos.Count == 0)
                {
                    var emptyLabel = new Label
                    {
                        Text = "W wybranej parafii nie ma jeszcze dostępnych róż różańcowych.",
                        HorizontalTextAlignment = TextAlignment.Center,
                        Margin = new Thickness(20, 30),
                        TextColor = (Color)Application.Current.Resources["FadedText"]
                    };
                    RosariesContainer.Children.Add(emptyLabel);
                    return;
                }

                foreach (var rosary in rosaryInfos)
                {
                    try
                    {
                        var border = CreateRosaryCard(rosary);
                        RosariesContainer.Children.Add(border);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Błąd tworzenia kafelka: {ex.Message}");
                    }
                }
            }
            finally
            {
                RosariesContainer.BatchCommit();
            }
        });
    }

    /// <summary>
    /// Tworzy wizualny kafelek pojedynczej róży różańcowej w oparciu o styl zasobu <c>ListElement</c>, prezentujący nazwę grupy, liczbę członków oraz ewentualny status pełnej róży lub oczekującej prośby.
    /// Dodaje obsługę gestu dotknięcia, która blokuje wybór niedostępnych róż z odpowiednim komunikatem albo podświetla wybraną różę kolorem drugorzędnym i zapamiętuje jej identyfikator oraz nazwę.
    /// </summary>
    /// <param name="rosary">Model informacji o róży różańcowej zawierający jej identyfikator, nazwę, liczbę członków oraz flagi dostępności.</param>
    /// <returns>Skonfigurowana kontrolka <see cref="Border"/> gotowa do umieszczenia na liście wyboru róż.</returns>
    private Border CreateRosaryCard(RosaryInfo rosary)
    {
        var colorPrimary = (Color)Application.Current.Resources["Primary"];
        var colorMenu = (Color)Application.Current.Resources["Secondary"];
        var colorFadedText = (Color)Application.Current.Resources["FadedText"];
        var colorAccent = (Color)Application.Current.Resources["Tertiary"];
        var borderStyle = (Style)Application.Current.Resources["ListElement"];

        bool isUnavailable = rosary.IsFull || rosary.IsPending || rosary.IsMember;

        var border = new Border
        {
            Style = borderStyle,
            Opacity = isUnavailable ? 0.65 : 1.0
        };

        var tapGesture = new TapGestureRecognizer { CommandParameter = rosary.Id };
        tapGesture.Tapped += async (s, e) =>
        {
            if (rosary.IsMember)
            {
                await DisplayAlertAsync("Informacja", $"Należysz już do róży \"{rosary.Name}\".", "OK");
                return;
            }

            if (rosary.IsPending)
            {
                await DisplayAlertAsync("Oczekiwanie", $"Twoje zgłoszenie o dostęp do komunikatów z róży \"{rosary.Name}\" już oczekuje na zatwierdzenie przez Zelatora.", "OK");
                return;
            }

            if (rosary.IsFull)
            {
                await DisplayAlertAsync("Brak wolnych miejsc", $"Róża \"{rosary.Name}\" ma już komplet 20 członków.", "OK");
                return;
            }

            foreach (var child in RosariesContainer.Children)
            {
                if (child is Border b)
                {
                    b.BackgroundColor = colorPrimary;
                }
            }

            border.BackgroundColor = colorMenu;
            _selectedRosaryId = rosary.Id;
            _selectedRosaryName = rosary.Name;
        };
        border.GestureRecognizers.Add(tapGesture);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10
        };

        var nameLabel = new Label
        {
            Text = rosary.Name,
            VerticalOptions = LayoutOptions.Center,
            FontAttributes = FontAttributes.Bold
        };

        string statusText = rosary.IsMember
            ? "Należysz"
            : rosary.IsPending
                ? "Oczekuje"
                : rosary.IsFull
                    ? $"Pełna ({rosary.MemberCount}/20)"
                    : $"{rosary.MemberCount}/20 osób";

        var statusLabel = new Label
        {
            Text = statusText,
            VerticalOptions = LayoutOptions.Center,
            FontSize = 12,
            TextColor = rosary.IsPending || rosary.IsMember ? colorAccent : colorFadedText
        };

        grid.Add(nameLabel, 0, 0);
        grid.Add(statusLabel, 1, 0);
        border.Content = grid;

        return border;
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku zatwierdzającego chęć dołączenia do zaznaczonej róży różańcowej.
    /// Zapobiega wielokrotnemu wysłaniu żądania, sprawdza wybór róży, wysyła zgłoszenie przez <see cref="RosaryService"/> i po powodzeniu wyświetla potwierdzenie z nazwą róży oraz przekierowuje na stronę główną <c>//Home</c>.
    /// </summary>
    /// <param name="sender">Przycisk lub kafelek wywołujący wysłanie prośby o dołączenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void JoinButton_Tapped(object sender, TappedEventArgs e)
    {
        if (_isJoining)
        {
            return;
        }

        if (_selectedRosaryId == -1)
        {
            await DisplayAlertAsync("Błąd", "Najpierw wybierz dostępną różę z listy!", "OK");
            return;
        }

        _isJoining = true;
        try
        {
            var result = await _rosaryService.JoinRosaryAsync(UserId, _selectedRosaryId);

            if (result.IsSuccess)
            {
                string displayName = string.IsNullOrWhiteSpace(_selectedRosaryName)
                    ? $"nr {_selectedRosaryId}"
                    : $"\"{_selectedRosaryName}\"";

                await DisplayAlertAsync(
                    "Zgłoszenie wysłane",
                    $"Wysłano zgłoszenie o dostęp do komunikatów z róży {displayName}. Poczekaj na zatwierdzenie przez Zelatora.",
                    "OK");

                await Shell.Current.GoToAsync("//Home");
            }
            else
            {
                await DisplayAlertAsync("Nie udało się wysłać zgłoszenia", result.ErrorMessage, "OK");
            }
        }
        finally
        {
            _isJoining = false;
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku zmiany parafii na ekranie dołączania do róży.
    /// Przekazuje identyfikator bieżącego użytkownika i nawiguje do strony <c>SelectParish</c> w celu wyboru innej parafii.
    /// </summary>
    /// <param name="sender">Kontrolka wywołująca przejście do wyboru parafii.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void SelectParish_Tapped(object sender, TappedEventArgs e)
    {
        var navigationParameter = new Dictionary<string, object> { { "UserId", UserId } };
        await Shell.Current.GoToAsync("SelectParish", navigationParameter);
    }
}
