using CommunityToolkit.Maui.Views;
using MauiApp1.Models;

namespace MauiApp1.Components;

/// <summary>
/// Okno dialogowe umożliwiające wybór parafii z dynamicznie generowanej listy podczas rejestracji lub dołączania do róży różańcowej.
/// Zapisuje identyfikator i nazwę wybranej parafii w lokalnych preferencjach aplikacji (<see cref="Preferences"/>) oraz wyróżnia aktualnie zaznaczoną pozycję.
/// </summary>
public partial class ParishPickerPopup : Popup
{
    private bool _isInitializing;

    /// <summary>
    /// Inicjalizuje okno wyboru parafii, ładuje jego układ XAML i uruchamia generowanie kafelków dostępnych parafii.
    /// Lista jest budowana na podstawie kolekcji pobranej wcześniej z serwera API za pośrednictwem serwisu parafii.
    /// </summary>
    /// <param name="val">Kolekcja obiektów <see cref="Parish"/> reprezentujących parafie dostępne do wyboru.</param>
    public ParishPickerPopup(List<Parish> val)
    {
        InitializeComponent();
        GenerateForParish(val);
    }

    /// <summary>
    /// Generuje na głównym wątku interfejsu listę wizualnych kafelków parafii wraz z domyślną opcją braku wyboru parafii.
    /// Odczytuje zapisany w <see cref="Preferences"/> klucz <c>ParishId</c>, aby podświetlić aktualnie wybraną parafię kolorem akcentu.
    /// </summary>
    /// <param name="lista">Lista modeli <see cref="Parish"/>, dla których mają zostać utworzone interaktywne elementy wyboru.</param>
    public void GenerateForParish(List<Parish> lista)
    {
        _isInitializing = true;

        int selected = Preferences.Get("ParishId", 0);

        MainThread.BeginInvokeOnMainThread(() =>
        {
            Picker.BatchBegin();
            try
            {
                Picker.Children.Clear();

                Parish defaultOption = new Parish { Id = 0, Name = "Nie wybieraj żadnej parafi" };
                var defaultBorder = CreateOption(defaultOption);
                if (selected == 0)
                {
                    defaultBorder.BackgroundColor = (Color)Application.Current.Resources["TertiaryFaded"];
                }
                Picker.Children.Add(defaultBorder);

                foreach (Parish item in lista)
                {
                    try
                    {
                        Border border = CreateOption(item);
                        if (item.Id == selected)
                        {
                            border.BackgroundColor = (Color)Application.Current.Resources["TertiaryFaded"];
                        }
                        Picker.Children.Add(border);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Błąd tworzenia kafelka: {ex.Message}");
                    }
                }
            }
            finally
            {
                Picker.BatchCommit();
            }
        });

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
}
