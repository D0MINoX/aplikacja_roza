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
        GenerateForParish(_allParishes);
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

    /// <summary>
    /// Generuje na głównym wątku interfejsu listę wizualnych kafelków parafii pasujących do frazy z pola wyszukiwania, wraz z opcją braku wyboru parafii (widoczną przy pustej frazie).
    /// Odczytuje zapisany w <see cref="Preferences"/> klucz <c>ParishId</c>, aby podświetlić aktualnie wybraną parafię kolorem akcentu.
    /// </summary>
    /// <param name="lista">Lista modeli <see cref="Parish"/>, dla których mają zostać utworzone interaktywne elementy wyboru.</param>
    public void GenerateForParish(List<Parish> lista)
    {
        _isInitializing = true;

        int selected = Preferences.Get("ParishId", 0);
        string query = SearchEntry.Text ?? string.Empty;

        Picker.BatchBegin();
        try
        {
            Picker.Children.Clear();

            if (string.IsNullOrWhiteSpace(query))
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
                if (!Matches(item.Name, query))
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

            if (count == 0 && !string.IsNullOrWhiteSpace(query))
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
        border.Content = label;

        return border;
    }

    private async void CloseTapped(object sender, EventArgs e)
        => await CloseAsync();
}
