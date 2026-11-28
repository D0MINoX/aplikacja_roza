using CommunityToolkit.Maui.Extensions;
using MauiApp1.Components;
using MauiApp1.Models;
using System.Text.Json;

namespace MauiApp1;

/// <summary>
/// Strona umożliwiająca szybkie przeglądanie rozważań różańcowych z ręcznym wyborem części, tajemnicy oraz dnia miesiąca.
/// Obsługuje odczyt z lokalnej pamięci podręcznej JSON, automatyczne pobieranie paczek offline, otwieranie zewnętrznych nagrań wideo oraz przejście do widoku pełnoekranowego.
/// </summary>
public partial class RosaryMeditationsPage : ContentPage
{
    public int date;
    public string Link;
    public MeditationsService _meditationService;
    private bool _isBusy = false;

    private static readonly Dictionary<string, List<string>> _itemsMap = new()
    {
        ["Group"] = new()
        {
            "Radosne",
            "Światła",
            "Bolesne",
            "Chwalebne"
        },
        ["Radosne"] = new()
        {
            "Zwiastowanie Najświętszej Maryi Pannie",
            "Nawiedzenie św. Elżbiety",
            "Narodzenie Pana Jezusa",
            "Ofiarowanie Pana Jezusa w świątyni",
            "Odnalezienie Pana Jezusa w świątyni"
        },
        ["Światła"] = new()
        {
            "Chrzest Pana Jezusa w Jordanie",
            "Objawienie się Pana Jezusa w Kanie Galilejskiej",
            "Głoszenie Królestwa Bożego i wzywanie do nawrócenia",
            "Przemienienie na górze Tabor",
            "Ustanowienie Eucharystii"
        },
        ["Bolesne"] = new()
        {
            "Modlitwa Pana Jezusa w Ogrójcu",
            "Biczowanie Pana Jezusa",
            "Cierniem ukoronowanie Pana Jezusa",
            "Dźwiganie krzyża na Kalwarię",
            "Ukrzyżowanie i śmierć Pana Jezusa"
        },
        ["Chwalebne"] = new()
        {
            "Zmartwychwstanie Pana Jezusa",
            "Wniebowstąpienie Pana Jezusa",
            "Zesłanie Ducha Świętego",
            "Wniebowzięcie Najświętszej Maryi Panny",
            "Ukoronowanie Najświętszej Maryi Panny na Królową Nieba i Ziemi"
        }
    };

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="RosaryMeditationsPage"/> oraz tworzy kontrolki z pliku XAML.
    /// Przypisuje wstrzyknięty serwis rozważań odpowiedzialny za komunikację z serwerem API.
    /// </summary>
    /// <param name="meditationService">Serwis pobierający pojedyncze lub zbiorcze rozważania różańcowe z backendu.</param>
    public RosaryMeditationsPage(MeditationsService meditationService)
    {
        InitializeComponent();
        _meditationService = meditationService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony rozważań na ekranie.
    /// Przywraca z preferencji aplikacji ostatnio wybrany dzień, część oraz tajemnicę różańca, ustawia etykiety nagłówkowe i uruchamia załadowanie treści.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();

        _isBusy = true;

        // 1. Odczytujemy dane
        date = Preferences.Default.Get("LastDate", 1);
        string savedGroup = Preferences.Default.Get("LastGroup", "Radosne");
        string savedMystery = Preferences.Default.Get("LastMystery", "Zwiastowanie Najświętszej Maryi Pannie");

        GroupLabel.Text = savedGroup;
        DetailLabel.Text = savedMystery;

        _isBusy = false;

        UpdateDate();
    }

    /// <summary>
    /// Aktualizuje wyświetlaną datę, zapisuje ją w preferencjach i wczytuje rozważanie dla bieżącej tajemnicy.
    /// Najpierw sprawdza lokalny plik offline, w razie potrzeby pobiera cały zestaw rozważań danej tajemnicy (gdy włączono tryb offline), a ostatecznie odpytuje serwer API.
    /// </summary>
    private async void UpdateDate()
    {
        if (_isBusy)
        {
            return;
        }

        try
        {
            DateLabel.Text = "dzień " + date;
            Preferences.Default.Set("LastDate", date);

            string selectedMystery = Preferences.Default.Get("LastMystery", "Zwiastowanie Najświętszej Maryi Pannie");
            if (string.IsNullOrEmpty(selectedMystery))
            {
                return;
            }

            MeditationLabel.Text = "Ładowanie ....";

            var localData = await GetMeditationFromLocalFile(this.date, selectedMystery);

            if (localData != null)
            {
                ApplyMeditationData(localData);
                return;
            }

            bool autoDownload = Preferences.Default.Get("AutoDownloadMeditations", false);

            if (autoDownload)
            {
                bool downloaded = await DownloadAllMeditationsForMystery(selectedMystery);
                if (downloaded)
                {
                    var freshLocalData = await GetMeditationFromLocalFile(this.date, selectedMystery);
                    if (freshLocalData != null)
                    {
                        ApplyMeditationData(freshLocalData);
                        return;
                    }
                }
            }

            var data = await _meditationService.GetMeditationData(this.date, selectedMystery);
            ApplyMeditationData(data);
        }
        catch (Exception ex)
        {
            MeditationLabel.Text = "Błąd połączenia";
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka odtwarzania zewnętrznego materiału wideo (np. YouTube) przypisanego do rozważania.
    /// Otwiera zapisany adres URL (<see cref="Link"/>) w preferowanej przeglądarce systemowej urządzenia.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka multimedialnego wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia lub kliknięcia.</param>
    private async void PlayTapped(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;

        await Browser.Default.OpenAsync(
            new Uri(Link),
            BrowserLaunchMode.SystemPreferred);
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku przejścia do poprzedniego dnia rozważań.
    /// Zmniejsza numer dnia w przedziale 1–31 (z zawinięciem do 31) i wywołuje odświeżenie treści rozważania.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku nawigacji wstecz wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia nawigacji między dniami.</param>
    private async void PreviousTapped(object sender, EventArgs e)
    {
        if (--date < 1)
        {
            date = 31;
        }

        UpdateDate();
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku przejścia do następnego dnia rozważań.
    /// Zwiększa numer dnia w przedziale 1–31 (z zawinięciem do 1) i wywołuje ponowne pobranie treści rozważania.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku nawigacji dalej wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia nawigacji między dniami.</param>
    private async void NextTapped(object sender, EventArgs e)
    {
        if (++date > 31)
        {
            date = 1;
        }

        UpdateDate();
    }

    /// <summary>
    /// Obsługuje dotknięcie obszaru tekstu rozważania w celu otwarcia go w trybie pełnoekranowym.
    /// Jeżeli treść rozważania jest dostępna, przekazuje ją w parametrze <c>MeditationContent</c> i nawiguje do trasy <c>FullMeditation</c>.
    /// </summary>
    /// <param name="sender">Kontrolka zawierająca treść rozważania wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void MeditationTapped(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;

        string textToSend = MeditationLabel.Text;

        if (string.IsNullOrWhiteSpace(textToSend) || textToSend == "Brak rozważania")
        {
            return;
        }

        var navigationParameter = new Dictionary<string, object>
        {
            { "MeditationContent", textToSend }
        };
        await Shell.Current.GoToAsync("FullMeditation", navigationParameter);
    }

    /// <summary>
    /// Obsługuje dotknięcie selektora części różańca na górze ekranu.
    /// Wyświetla okno modalne <see cref="PickerPopup"/> z listą czterech części różańcowych (Radosne, Światła, Bolesne, Chwalebne).
    /// </summary>
    /// <param name="sender">Kontrolka wyboru grupy tajemnic wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    public async void GroupTapped(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        await this.ShowPopupAsync(new PickerPopup(_itemsMap["Group"], "Group"));
    }

    /// <summary>
    /// Obsługuje dotknięcie selektora konkretnej tajemnicy różańcowej.
    /// Odczytuje aktualnie wybraną część różańca z preferencji i otwiera okno modalne <see cref="PickerPopup"/> z listą pięciu należących do niej tajemnic.
    /// </summary>
    /// <param name="sender">Kontrolka wyboru szczegółowej tajemnicy wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    public async void DetailsTapped(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        _isBusy = true;
        var group = Preferences.Default.Get("LastGroup", "Radosne");
        await this.ShowPopupAsync(new PickerPopup(_itemsMap[group], "Mystery"));
    }

    /// <summary>
    /// Wypełnia kontrolki interfejsu użytkownika danymi pobranego rozważania.
    /// Ustawia tekst etykiety <c>MeditationLabel</c> oraz pokazuje lub ukrywa kafelek <c>YTTile</c> zależnie od obecności linku zewnętrznego.
    /// </summary>
    /// <param name="data">Obiekt <see cref="LocalMeditation"/> zawierający treść i opcjonalny link wideo dla danego dnia.</param>
    private void ApplyMeditationData(LocalMeditation data)
    {
        MeditationLabel.Text = data?.Content ?? "Brak rozważania";
        if (string.IsNullOrEmpty(data?.Link))
        {
            YTTile.IsVisible = false;
        }
        else
        {
            YTTile.IsVisible = true;
            Link = data.Link;
        }
    }

    /// <summary>
    /// Odczytuje zapisane lokalnie rozważanie dla wskazanego dnia i tajemnicy z pliku JSON pamięci podręcznej.
    /// Zwraca <see langword="null"/>, gdy plik dla danej tajemnicy nie istnieje lub nie uda się go poprawnie zdeserializować.
    /// </summary>
    /// <param name="day">Numer dnia miesiąca (1–31) poszukiwanego rozważania.</param>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej identyfikująca plik pamięci podręcznej.</param>
    /// <returns>Obiekt <see cref="LocalMeditation"/> odczytany z dysku lub <see langword="null"/> w razie jego braku.</returns>
    private async Task<LocalMeditation> GetMeditationFromLocalFile(int day, string mystery)
    {
        try
        {
            string path = GetFileName(mystery);
            if (!File.Exists(path))
            {
                return null;
            }

            string json = await File.ReadAllTextAsync(path);
            var allMeditations = JsonSerializer.Deserialize<List<LocalMeditation>>(json);

            return allMeditations?.FirstOrDefault(m => m.Date == day);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Pobiera z serwera API pełną listę rozważań dla podanej tajemnicy i zapisuje ją w lokalnym pliku JSON.
    /// Zapewnia dostęp offline do wszystkich dni wybranej tajemnicy przy kolejnych otwarciach widoku.
    /// </summary>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej, dla której pobierany jest komplet rozważań.</param>
    /// <returns>Wartość <see langword="true"/>, jeśli pobranie i zapis pliku zakończyły się sukcesem; w przeciwnym razie <see langword="false"/>.</returns>
    private async Task<bool> DownloadAllMeditationsForMystery(string mystery)
    {
        try
        {
            var list = await _meditationService.GetAllMeditationsForMystery(mystery);

            if (list != null && list.Any())
            {
                string path = GetFileName(mystery);
                string json = JsonSerializer.Serialize(list);
                await File.WriteAllTextAsync(path, json);
                return true;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Błąd pobierania całości: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// Generuje bezpieczną ścieżkę pliku JSON w katalogu danych aplikacji dla podanej tajemnicy różańcowej.
    /// Zamienia spacje na podkreślenia i przycina nazwę tajemnicy do maksymalnie 20 pierwszych znaków.
    /// </summary>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej służąca do wyznaczenia nazwy pliku.</param>
    /// <returns>Pełna ścieżka systemowa do lokalnego pliku pamięci podręcznej rozważań.</returns>
    private string GetFileName(string mystery)
    {
        string safeName = mystery.Replace(" ", "_").Substring(0, Math.Min(mystery.Length, 20));
        return Path.Combine(FileSystem.AppDataDirectory, $"meditations_{safeName}.json");
    }
}
