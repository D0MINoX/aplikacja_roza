using CommunityToolkit.Maui.Views;
using MauiApp1.Models;
using MauiApp1.Views;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MauiApp1.Components;

/// <summary>
/// Uniwersalne okno dialogowe wyboru części różańca (Radosne, Światła, Bolesne, Chwalebne) lub konkretnej tajemnicy różańcowej.
/// Odpowiada za aktualizację preferencji użytkownika (<c>LastGroup</c>, <c>LastMystery</c>, <c>LastDate</c>) oraz dynamiczną zmianę motywu kolorystycznego aplikacji.
/// </summary>
public partial class PickerPopup : Popup
{
    private bool _isInitializing;
    private string name;

    /// <summary>
    /// Inicjalizuje okno dialogowe wyboru dla wskazanego trybu (<c>Group</c> lub wybór tajemnicy) i generuje listę dostępnych opcji.
    /// Dopasowuje nagłówek okna oraz podświetlenie aktualnej pozycji do przekazanego trybu działania.
    /// </summary>
    /// <param name="val">Lista nazw części różańca lub tytułów tajemnic do wyświetlenia w oknie wyboru.</param>
    /// <param name="name">Nazwa trybu wyboru (<c>"Group"</c> dla wyboru części różańca lub inna wartość dla wyboru tajemnicy).</param>
    public PickerPopup(List<string> val, string name)
    {
        this.name = name;
        InitializeComponent();
        GenerateForMeditions(val);
    }

    /// <summary>
    /// Tworzy na głównym wątku UI kafelki wyboru dla wszystkich elementów przekazanej listy rozważań lub części różańca.
    /// Odczytuje z <see cref="Preferences"/> ostatnio wybraną część (<c>LastGroup</c>) lub tajemnicę (<c>LastMystery</c>), aby wyróżnić aktywną pozycję.
    /// </summary>
    /// <param name="lista">Kolekcja tekstowych nazw części różańca lub tajemnic, które zostaną wyrenderowane w kontenerze okna.</param>
    public void GenerateForMeditions(List<string> lista)
    {
        _isInitializing = true;

        string selected = "";
        if (name == "Group")
        {
            PickerLabel.Text = "Wybierz część różańca";
            selected = Preferences.Default.Get("LastGroup", "");
        }
        else
        {
            PickerLabel.Text = "Wybierz tajemnicę";
            selected = Preferences.Default.Get("LastMystery", "");
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            Picker.BatchBegin();
            try
            {
                Picker.Children.Clear();

                foreach (var item in lista)
                {
                    try
                    {
                        Border border = CreateOption(item);
                        if (item == selected)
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
    /// Buduje pojedynczy kafelek wizualny <see cref="Border"/> reprezentujący część różańca lub tajemnicę wraz z obsługą dotknięcia.
    /// Po kliknięciu elementu resetuje tło pozostałych pozycji, podświetla wybrany kafelek i wywołuje zapis wyboru.
    /// </summary>
    /// <param name="item">Tekstowa nazwa części różańca lub tajemnicy wyświetlana na kafelku.</param>
    /// <returns>Gotowa kontrolka <see cref="Border"/> z etykietą i skonfigurowanym gestem wyboru.</returns>
    private Border CreateOption(string item)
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
            foreach (var child in Picker.Children)
            {
                if (child is Border b)
                {
                    b.BackgroundColor = colorPrimary;
                }
            }

            border.BackgroundColor = colorSelected;
            OptionSelected(item);
        };
        border.GestureRecognizers.Add(tapGesture);

        var label = new Label
        {
            Text = item
        };
        border.Content = label;

        return border;
    }

    /// <summary>
    /// Zapisuje wybraną część różańca lub tajemnicę w <see cref="Preferences"/> oraz ustawia dzień rozważania z powrotem na pierwszy dzień cyklu.
    /// W przypadku zmiany części różańca automatycznie przypisuje pierwszą tajemnicę tej części, przełącza motyw kolorystyczny przez <see cref="ThemeManager"/> i zamyka okno.
    /// </summary>
    /// <param name="val">Wybrana przez użytkownika nazwa części różańca lub tytuł tajemnicy.</param>
    private void OptionSelected(string val)
    {
        if (name == "Group")
        {
            Preferences.Default.Set("LastGroup", val);
            switch (val)
            {
                case "Światła":
                    Preferences.Default.Set("LastMystery", "Chrzest Pana Jezusa w Jordanie");
                    break;
                case "Bolesne":
                    Preferences.Default.Set("LastMystery", "Modlitwa Pana Jezusa w Ogrójcu");
                    break;
                case "Chwalebne":
                    Preferences.Default.Set("LastMystery", "Zmartwychwstanie Pana Jezusa");
                    break;
                case "Radosne":
                default:
                    Preferences.Default.Set("LastMystery", "Zwiastowanie Najświętszej Maryi Pannie");
                    break;
            }

            ThemeManager.SetTheme(val);
        }
        else
        {
            Preferences.Default.Set("LastMystery", val);
        }

        Preferences.Default.Set("LastDate", 1);
        CloseAsync(); // Zamyka popup
    }
}
