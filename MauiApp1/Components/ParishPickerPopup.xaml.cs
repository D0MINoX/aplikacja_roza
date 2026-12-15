using CommunityToolkit.Maui.Views;
using MauiApp1.Models;
using System.Globalization;
using System.Text;

namespace MauiApp1.Components;

/// <summary>
/// Okno dialogowe umożliwiające wybór parafii z dynamicznie generowanej listy podczas rejestracji lub dołączania do róży różańcowej.
/// Zawiera pole wyszukiwania, które na bieżąco filtruje listę podczas wpisywania. Zapisuje identyfikator i nazwę wybranej parafii w lokalnych preferencjach aplikacji (<see cref="Preferences"/>) oraz wyróżnia aktualnie zaznaczoną pozycję.
/// </summary>
public partial class ParishPickerPopup : Popup
{
    public const string AllCitiesOption = "Wszystkie miejscowości";

    private bool _isInitializing;
    private List<Parish> _allParishes = new();

    /// <summary>
    /// Inicjalizuje okno wyboru parafii, ładuje jego układ XAML i uruchamia generowanie kafelków dostępnych parafii.
    /// Lista jest budowana na podstawie kolekcji pobranej wcześniej z serwera API za pośrednictwem serwisu parafii.
    /// </summary>
    /// <param name="val">Kolekcja obiektów <see cref="Parish"/> reprezentujących parafie dostępne do wyboru.</param>
    public ParishPickerPopup(List<Parish> val)
    {
        InitializeComponent();
        _allParishes = val ?? new List<Parish>();
        InitializeCityFilter();
        GenerateForParish(_allParishes);
        PopupKeyboardHelper.Attach(this, ParishScrollView);
    }

    private void InitializeCityFilter()
    {
        _isInitializing = true;
        try
        {
            CityPicker.ItemsSource = BuildCityOptions(_allParishes);
            CityPicker.SelectedIndex = 0;
        }
        finally
        {
            _isInitializing = false;
        }
    }

    /// <summary>
    /// Tworzy posortowaną listę unikalnych miejscowości na podstawie kolekcji parafii, z domyślną opcją <see cref="AllCitiesOption"/> na początku.
    /// </summary>
    public static List<string> BuildCityOptions(IEnumerable<Parish> parishes)
    {
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var parish in parishes)
        {
            string? trimmed = parish.City?.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                continue;
            }

            string key = Normalize(trimmed);
            if (!seen.ContainsKey(key))
            {
                seen[key] = trimmed;
            }
        }

        var polishComparer = StringComparer.Create(new CultureInfo("pl-PL"), ignoreCase: true);
        var options = new List<string>(seen.Count + 1) { AllCitiesOption };
        options.AddRange(seen.Values.OrderBy(c => c, polishComparer));
        return options;
    }

    /// <summary>
    /// Sprawdza, czy miejscowość parafii pasuje do wybranej w filtrze miejscowości (ignorując wielkość liter i polskie znaki).
    /// </summary>
    public static bool MatchesCity(string? parishCity, string? selectedCity)
    {
        if (string.IsNullOrWhiteSpace(selectedCity) || selectedCity == AllCitiesOption)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(parishCity))
        {
            return false;
        }

        return Normalize(parishCity.Trim()) == Normalize(selectedCity.Trim());
    }

    /// <summary>
    /// Sprawdza, czy parafia spełnia jednocześnie wybrany filtr miejscowości oraz frazę wpisaną w wyszukiwarce (dopasowanie po nazwie parafii lub miejscowości).
    /// </summary>
    public static bool MatchesParish(Parish parish, string query, string? selectedCity)
    {
        if (!MatchesCity(parish.City, selectedCity))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return Matches(parish.Name, query) || Matches(parish.City ?? string.Empty, query);
    }

    /// <summary>
    /// Sprawdza, czy nazwa parafii zawiera wpisaną frazę, ignorując wielkość liter oraz polskie znaki diakrytyczne.
    /// </summary>
    /// <param name="name">Nazwa parafii do sprawdzenia.</param>
    /// <param name="query">Fraza wpisana przez użytkownika; pusta fraza pasuje do każdej nazwy.</param>
    /// <returns><c>true</c>, gdy nazwa pasuje do frazy; w przeciwnym razie <c>false</c>.</returns>
    public static bool Matches(string name, string query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        return Normalize(name ?? string.Empty).Contains(Normalize(query.Trim()), StringComparison.Ordinal);
    }

    private static string Normalize(string text)
    {
        string decomposed = text.ToLowerInvariant().Replace('ł', 'l').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Odświeża listę parafii po każdej zmianie tekstu w polu wyszukiwania.
    /// </summary>
    /// <param name="sender">Pole wyszukiwania parafii.</param>
    /// <param name="e">Argumenty zdarzenia zmiany tekstu.</param>
    private void SearchEntry_TextChanged(object? sender, TextChangedEventArgs e)
    {
        GenerateForParish(_allParishes);
    }

    private void SearchEntry_Completed(object? sender, EventArgs e)
        => SearchEntry.Unfocus();

    private void CityPicker_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        GenerateForParish(_allParishes);
    }

    /// <summary>
    /// Generuje na głównym wątku interfejsu listę wizualnych kafelków parafii pasujących do wybranej miejscowości oraz frazy z pola wyszukiwania, wraz z opcją braku wyboru parafii (widoczną przy braku aktywnych filtrów).
    /// Odczytuje zapisany w <see cref="Preferences"/> klucz <c>ParishId</c>, aby podświetlić aktualnie wybraną parafię kolorem akcentu.
    /// </summary>
    /// <param name="lista">Lista modeli <see cref="Parish"/>, dla których mają zostać utworzone interaktywne elementy wyboru.</param>
    public void GenerateForParish(List<Parish> lista)
    {
        _isInitializing = true;

        int selected = Preferences.Get("ParishId", 0);
        string query = SearchEntry.Text ?? string.Empty;
        string? selectedCity = CityPicker.SelectedItem as string;
        bool hasCityFilter = !string.IsNullOrWhiteSpace(selectedCity) && selectedCity != AllCitiesOption;

        Picker.BatchBegin();
        try
        {
            Picker.Children.Clear();

            if (string.IsNullOrWhiteSpace(query) && !hasCityFilter)
            {
                Parish defaultOption = new Parish { Id = 0, Name = "Nie wybieraj żadnej parafi" };
                var defaultBorder = CreateOption(defaultOption);
                if (selected == 0)
                {
                    defaultBorder.BackgroundColor = (Color)Application.Current.Resources["TertiaryFaded"];
                }
                Picker.Children.Add(defaultBorder);
            }

            int count = 0;
            foreach (Parish item in lista)
            {
                if (!MatchesParish(item, query, selectedCity))
                {
                    continue;
                }

                try
                {
                    Border border = CreateOption(item);
                    if (item.Id == selected)
                    {
                        border.BackgroundColor = (Color)Application.Current.Resources["TertiaryFaded"];
                    }
                    Picker.Children.Add(border);
                    count++;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Błąd tworzenia kafelka: {ex.Message}");
                }
            }

            if (count == 0 && (!string.IsNullOrWhiteSpace(query) || hasCityFilter))
            {
                var empty = new Label
                {
                    Text = "Nie znaleziono parafii.",
                    HorizontalTextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 10)
                };
                empty.SetDynamicResource(Label.TextColorProperty, "FadedText");
                Picker.Children.Add(empty);
            }
        }
        finally
        {
            Picker.BatchCommit();
        }

        _isInitializing = false;
    }

    /// <summary>
    /// Tworzy pojedynczy, ostylowany kontener <see cref="Border"/> z nazwą parafii i dołączonym rozpoznawaniem gestu dotknięcia.
    /// Po wybraniu kafelka przez użytkownika aktualizuje kolory zaznaczenia, zapisuje <c>ParishId</c> oraz <c>ParishName</c> w preferencjach i zamyka popup.
    /// </summary>
    /// <param name="item">Obiekt <see cref="Parish"/> zawierający identyfikator oraz nazwę parafii dla tworzonego kafelka.</param>
    /// <returns>Skonfigurowana kontrolka <see cref="Border"/> gotowa do dodania do kontenera listy wyboru.</returns>
    private Border CreateOption(Parish item)
    {
        var colorPrimary = (Color)Application.Current.Resources["Primary"];
        var colorSelected = (Color)Application.Current.Resources["TertiaryFaded"];
        var borderStyle = (Style)Application.Current.Resources["ListElement"];

        var border = new Border
        {
            Style = borderStyle
        };

        var tapGesture = new TapGestureRecognizer { CommandParameter = item };
        tapGesture.Tapped += (s, e) =>
        {
            if (_isInitializing)
            {
                return;
            }

            foreach (var child in Picker.Children)
            {
                if (child is Border b)
                {
                    b.BackgroundColor = colorPrimary;
                }
            }

            border.BackgroundColor = colorSelected;

            Preferences.Set("ParishId", item.Id);
            Preferences.Set("ParishName", item.Name);

            CloseAsync();
        };
        border.GestureRecognizers.Add(tapGesture);

        var label = new Label
        {
            Text = item.Name
        };

        if (item.Id != 0 && !string.IsNullOrWhiteSpace(item.City))
        {
            var cityLabel = new Label
            {
                Text = item.City.Trim(),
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

    private async void CloseTapped(object sender, EventArgs e)
        => await CloseAsync();
}
