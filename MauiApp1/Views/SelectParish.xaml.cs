using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona umożliwiająca użytkownikowi wybór parafii przed wyświetleniem dostępnych w niej róż różańcowych.
/// Pobiera listę parafii z serwera z możliwością ponowienia próby w razie błędu sieci i przekazuje wybraną parafię do widoku dołączania do róży.
/// </summary>
[QueryProperty(nameof(UserId), "UserId")]
public partial class SelectParish : ContentPage
{
    private readonly ParishService _parishService;
    private bool _loadingParishes;

    public int UserId { get; set; }
    private int selectedParish { get; set; }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="SelectParish"/> oraz ładuje definicję widoku z pliku XAML.
    /// Zapisuje referencję do serwisu parafii odpowiedzialnego za pobranie listy dostępnych parafii z API.
    /// </summary>
    /// <param name="parishService">Serwis komunikacji z API dostarczający wykaz parafii.</param>
    public SelectParish(ParishService parishService)
    {
        InitializeComponent();
        _parishService = parishService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie pojawienia się strony wyboru parafii na ekranie.
    /// Uruchamia procedurę pobrania i wygenerowania kafelków parafii.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        RosariesShow();
    }

    /// <summary>
    /// Pobiera z serwera listę parafii i wypełnia kontener <c>ParishContainer</c> interaktywnymi kafelkami wyboru.
    /// W przypadku błędu połączenia prezentuje okno dialogowe z opcją natychmiastowego ponowienia próby bez opuszczania strony.
    /// </summary>
    private async void RosariesShow()
    {
        if (_loadingParishes)
        {
            return;
        }

        _loadingParishes = true;
        try
        {
            while (true)
            {
                var result = await _parishService.AllParish();
                if (result.isSuccess && result.Data is not null)
                {
                    ParishContainer.Children.Clear();
                    selectedParish = 0;
                    foreach (var parish in result.Data)
                    {
                        ParishContainer.Children.Add(CreateRosaryCard(parish));
                    }

                    return;
                }

                bool retry = await DisplayAlertAsync(
                    "Błąd połączenia",
                    "Nie udało się pobrać listy parafii.",
                    "Spróbuj ponownie",
                    "Anuluj");
                if (!retry)
                {
                    return;
                }
            }
        }
        finally
        {
            _loadingParishes = false;
        }
    }

    /// <summary>
    /// Tworzy wizualny kafelek reprezentujący pojedynczą parafię na liście przy użyciu stylu <c>ListElement</c>.
    /// Podpina gest dotknięcia, który podświetla wybrany kafelek kolorem drugorzędnym, odznacza pozostałe pozycje i zapamiętuje identyfikator wybranej parafii.
    /// </summary>
    /// <param name="parish">Obiekt modelu parafii zawierający jej identyfikator oraz nazwę.</param>
    /// <returns>Gotowa kontrolka <see cref="Border"/> reprezentująca kafelek parafii.</returns>
    private Border CreateRosaryCard(Parish parish)
    {
        var colorPrimary = (Color)Application.Current.Resources["Primary"];
        var colorMenu = (Color)Application.Current.Resources["Secondary"];
        var borderStyle = (Style)Application.Current.Resources["ListElement"];

        var border = new Border
        {
            Style = borderStyle
        };

        var tapGesture = new TapGestureRecognizer { CommandParameter = parish.Id };
        tapGesture.Tapped += (s, e) =>
        {
            foreach (var child in ParishContainer.Children)
            {
                if (child is Border b)
                {
                    b.BackgroundColor = colorPrimary;
                }
            }

            border.BackgroundColor = colorMenu;
            selectedParish = parish.Id;
        };
        border.GestureRecognizers.Add(tapGesture);

        var label = new Label
        {
            Text = parish.Name
        };
        border.Content = label;

        return border;
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku zatwierdzającego wybór parafii.
    /// Sprawdza, czy użytkownik wskazał parafię na liście, a następnie nawiguje do strony <c>JoinRosary</c> z przekazanym identyfikatorem użytkownika oraz wybranej parafii.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku zatwierdzenia wyboru wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void Select_Tapped(object sender, TappedEventArgs e)
    {
        if (selectedParish == 0)
        {
            await DisplayAlertAsync("Błąd", "Najpierw wybierz parafię z listy!", "OK");
            return;
        }

        var navigationParameter = new Dictionary<string, object> { { "UserId", UserId }, { "Parish", selectedParish } };
        await Shell.Current.GoToAsync("JoinRosary", navigationParameter);
    }
}
