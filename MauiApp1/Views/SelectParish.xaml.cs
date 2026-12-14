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
    private bool _updatingCityFilter;
    private List<Parish> _allParishes = new();

    /// <summary>
    /// Odświeża listę kafelków parafii na podstawie wybranej miejscowości oraz frazy z pola wyszukiwania (bez rozróżniania wielkości liter i polskich znaków),
    /// zachowując podświetlenie aktualnie wybranej parafii.
    /// </summary>
    private void RenderParishes()
    {
        string query = SearchEntry.Text ?? string.Empty;
        string? selectedCity = CityPicker.SelectedItem as string;
        ParishContainer.Children.Clear();

        int count = 0;
        foreach (var parish in _allParishes)
        {
            if (!Components.ParishPickerPopup.MatchesParish(parish, query, selectedCity))
            {
                continue;
            }

            var card = CreateRosaryCard(parish);
            if (parish.Id == selectedParish)
            {
                card.BackgroundColor = (Color)Application.Current.Resources["Secondary"];
            }

            ParishContainer.Children.Add(card);
            count++;
        }

        if (count == 0)
        {
            var empty = new Label
            {
                Text = "Nie znaleziono parafii.",
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(20)
            };
            empty.SetDynamicResource(Label.TextColorProperty, "FadedText");
            ParishContainer.Children.Add(empty);
        }
    }

    private void PopulateCityFilter()
    {
        _updatingCityFilter = true;
        try
        {
            CityPicker.ItemsSource = Components.ParishPickerPopup.BuildCityOptions(_allParishes);
            CityPicker.SelectedIndex = 0;
        }
        finally
        {
            _updatingCityFilter = false;
        }
    }

    private void CityPicker_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_updatingCityFilter)
        {
            return;
        }

        RenderParishes();
    }

    /// <summary>
    /// Filtruje listę parafii na bieżąco podczas wpisywania w polu wyszukiwania.
    /// </summary>
    /// <param name="sender">Pole wyszukiwania parafii.</param>
    /// <param name="e">Argumenty zdarzenia zmiany tekstu.</param>
    private void SearchEntry_TextChanged(object? sender, TextChangedEventArgs e)
    {
        RenderParishes();
    }

    private void SearchEntry_Completed(object? sender, EventArgs e)
        => SearchEntry.Unfocus();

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
                    _allParishes = result.Data;
                    selectedParish = 0;
                    PopulateCityFilter();
                    RenderParishes();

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
            SearchEntry.Unfocus();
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

        if (!string.IsNullOrWhiteSpace(parish.City))
        {
            var cityLabel = new Label
            {
                Text = parish.City.Trim(),
                FontSize = 12
            };
            cityLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");

            border.Content = new VerticalStackLayout
            {
                Spacing = 2,
                Children = { label, cityLabel }
            };
        }
        else
        {
            border.Content = label;
        }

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
