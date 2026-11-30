using CommunityToolkit.Maui.Views;
using MauiApp1.Models;
using MauiApp1.Services;
using System.Text.Json;

namespace MauiApp1.Views
{
    /// <summary>
    /// Strona umożliwiająca indywidualne odmawianie pełnej części różańca przypadającej na bieżący dzień tygodnia.
    /// Wyświetla pięć rozwijanych kart tajemnic z rozważaniami HTML oraz trwale zapisuje postęp ukończonych tajemnic i dni w lokalnym magazynie JSON.
    /// </summary>
    public partial class FullRosaryPage : ContentPage
    {
        public int date = 1;
        private bool _isBusy;
        private string _part = string.Empty;
        private RosaryPartProgress _progress = new();
        private readonly RosaryProgressStore _progressStore = new(
            Path.Combine(FileSystem.AppDataDirectory, "rosary-progress.json"));
        private readonly NotificationsService _notificationService;
        public MeditationsService _meditationService;
        public AuthService _authService;

        private static readonly Dictionary<string, List<string>> _mysteriesMap = new()
        {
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
        /// Inicjalizuje nową instancję strony <see cref="FullRosaryPage"/> oraz tworzy kontrolki zdefiniowane w pliku XAML.
        /// Zapisuje referencje do serwisów powiadomień, rozważań oraz uwierzytelniania wykorzystywanych podczas pracy widoku.
        /// </summary>
        /// <param name="notificationsService">Serwis odpowiedzialny za obsługę powiadomień lokalnych aplikacji.</param>
        /// <param name="meditationService">Serwis pobierający treści rozważań różańcowych z API.</param>
        /// <param name="authService">Serwis uwierzytelniania przechowujący informacje o sesji użytkownika.</param>
        public FullRosaryPage(NotificationsService notificationsService, MeditationsService meditationService, AuthService authService)
        {
            InitializeComponent();
            _notificationService = notificationsService;
            _meditationService = meditationService;
            _authService = authService;
        }

        /// <summary>
        /// Metoda cyklu życia wywoływana przy otwarciu zakładki pełnego różańca.
        /// Wyznacza część różańca przypisaną do dzisiejszego dnia tygodnia, wczytuje z pliku postęp użytkownika dla tej części i buduje listę pięciu tajemnic.
        /// </summary>
        protected override async void OnAppearing()
        {
            base.OnAppearing();
            if (_isBusy)
            {
                return;
            }

            _isBusy = true;
            try
            {
                _part = GetDefaultRosaryPartForToday();
                _progress = await _progressStore.LoadAsync(_part);
                date = _progress.Day;
                RenderMysteries();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                _part = string.Empty;
                MysteriesContainer.Children.Clear();
                await DisplayAlertAsync("Postęp różańca", "Nie udało się odczytać zapisanego postępu. Spróbuj ponownie otworzyć zakładkę.", "OK");
            }
            finally
            {
                _isBusy = false;
            }
        }

        /// <summary>
        /// Określa tradycyjną część różańca przypadającą do odmówienia w bieżącym dniu tygodnia.
        /// Przypisuje tajemnice Radosne na poniedziałek i sobotę, Bolesne na wtorek i piątek, Chwalebne na środę i niedzielę oraz Światła na czwartek.
        /// </summary>
        /// <returns>Nazwa części różańca odpowiadająca dzisiejszemu dniowi tygodnia.</returns>
        private string GetDefaultRosaryPartForToday()
        {
            return DateTime.Today.DayOfWeek switch
            {
                DayOfWeek.Monday => "Radosne",
                DayOfWeek.Tuesday => "Bolesne",
                DayOfWeek.Wednesday => "Chwalebne",
                DayOfWeek.Thursday => "Światła",
                DayOfWeek.Friday => "Bolesne",
                DayOfWeek.Saturday => "Radosne",
                DayOfWeek.Sunday => "Chwalebne",
                _ => "Radosne"
            };
        }

        /// <summary>
        /// Aktualizuje etykietę nagłówka z nazwą części różańca i numerem dnia oraz przebudowuje listę tajemnic.
        /// Czyści kontener <c>MysteriesContainer</c> i tworzy w nim po kolei pięć rozwijanych kart dla aktualnej części różańca.
        /// </summary>
        private void RenderMysteries()
        {
            DateLabel.Text = $"Różaniec ({_part}) — dzień {date}";
            MysteriesContainer.Children.Clear();
            for (int i = 0; i < _mysteriesMap[_part].Count; i++)
            {
                AddMystery(i, _mysteriesMap[_part][i], date, _part);
            }
        }

        /// <summary>
        /// Buduje rozwijaną kartę (<see cref="Expander"/>) pojedynczej tajemnicy zawierającą widok <see cref="WebView"/> oraz przycisk oznaczenia ukończenia.
        /// Leniwie wczytuje treść rozważania z pamięci offline lub z serwera dopiero przy rozwinięciu karty i zapisuje postęp w <see cref="RosaryProgressStore"/> po kliknięciu przycisku ukończenia.
        /// </summary>
        /// <param name="index">Zero-bazowy indeks tajemnicy w obrębie danej części różańca (od 0 do 4).</param>
        /// <param name="mystery">Pełna nazwa tajemnicy różańcowej wyświetlana w nagłówku i używana do pobrania rozważania.</param>
        /// <param name="day">Numer dnia rozważań (1–31), dla którego prezentowana jest karta tajemnicy.</param>
        /// <param name="part">Nazwa aktualnej części różańca wykorzystywana przy zapisie postępu.</param>
        private void AddMystery(int index, string mystery, int day, string part)
        {
            bool completed = _progress.IsComplete(day, index);
            var layout = new VerticalStackLayout();
            var header = new Label
            {
                Text = $"{index + 1}. {mystery}" + " ▾",
                FontSize = 20,
                FontAttributes = FontAttributes.Bold,
                Padding = new Thickness(4, 8)
            };
            var completeIndicator = new Label
            {
                Text = (completed ? " ✓ Ukończono" : ""),
                FontSize = 18,
                FontAttributes = FontAttributes.Bold,
                Padding = new Thickness(4, 8),
                IsVisible= completed
            };
            layout.Add(header);
            layout.Add(completeIndicator);
            //header.SetDynamicResource(Label.TextColorProperty, "Tertiary");
            var webView = new WebView();
            var complete = new Button
            {
                Text = completed ? "Ukończono ✓" : "Ukończono",
                IsEnabled = false,
                FontSize = 18,
                MinimumHeightRequest = 48,
                CornerRadius = 20
            };
            complete.SetDynamicResource(Button.BackgroundColorProperty, "Primary");
            complete.SetDynamicResource(Button.TextColorProperty, "Tertiary");
            var content = new VerticalStackLayout { Spacing = 4 };
            content.Children.Add(webView);
            content.Children.Add(complete);
            var expander = new Expander { Header = layout, Content = content };
            var border = new Border { Content = expander, Margin = 0, Padding = 0 };
            border.SetDynamicResource(StyleProperty, "MenuOption");
            border.MinimumHeightRequest = 50;
            MysteriesContainer.Children.Add(border);

            bool loading = false;
            bool loaded = false;
            expander.ExpandedChanged += async (_, _) =>
            {
                if (!expander.IsExpanded || loading || loaded)
                {
                    return;
                }

                loading = true;
                try
                {
                    LoadHtmlToWebView(webView, "<p>Ładowanie rozważania…</p>");
                    var meditation = await GetMeditationFromLocalFile(day, mystery);
                    if (meditation == null && Preferences.Default.Get("AutoDownloadMeditations", false))
                    {
                        await DownloadAllMeditationsForMystery(mystery);
                        meditation = await GetMeditationFromLocalFile(day, mystery);
                    }

                    meditation ??= await _meditationService.GetMeditationData(day, mystery);
                    loaded = !string.IsNullOrWhiteSpace(meditation?.Content);
                    LoadHtmlToWebView(
                        webView,
                        loaded
                            ? meditation!.Content
                            : "<p>Brak rozważania. Sprawdź połączenie, zwiń i ponownie rozwiń tajemnicę, aby spróbować jeszcze raz.</p>");
                    complete.IsEnabled = loaded && !completed;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                    LoadHtmlToWebView(webView, "<p>Nie udało się pobrać rozważania. Zwiń i ponownie rozwiń tajemnicę, aby spróbować jeszcze raz.</p>");
                }
                finally
                {
                    loading = false;
                }
            };

            complete.Clicked += async (_, _) =>
            {
                if (_isBusy || completed)
                {
                    return;
                }

                _isBusy = true;
                complete.IsEnabled = false;
                try
                {
                    _progress = await _progressStore.CompleteAsync(part, day, index);
                    completed = true;
                    complete.Text = "Ukończono ✓";
                    header.Text = $"{index + 1}. {mystery} ✓ Ukończono";
                    expander.IsExpanded = false;
                    if (_progress.Completed.TryGetValue(day, out var done) && done.Count == 5)
                    {
                        DateLabel.Text = $"Różaniec ({part}) — dzień {day} ukończony";
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                    complete.IsEnabled = true;
                    await DisplayAlertAsync("Zapis postępu", "Nie udało się zapisać ukończenia. Spróbuj ponownie.", "OK");
                }
                finally
                {
                    _isBusy = false;
                }
            };
        }

        /// <summary>
        /// Opakowuje treść rozważania w pełny szablon HTML5 z regułami bezpieczeństwa CSP oraz stylami dostosowanymi do jasnego lub ciemnego motywu.
        /// Przypisuje wygenerowany dokument jako źródło wskazanej kontrolki <see cref="WebView"/> wewnątrz rozwijanej karty tajemnicy.
        /// </summary>
        /// <param name="meditationWebView">Docelowa kontrolka <see cref="WebView"/>, w której ma zostać wyrenderowana treść HTML.</param>
        /// <param name="contentHtml">Kod HTML rozważania lub komunikatu informacyjnego do osadzenia w sekcji <c>body</c>.</param>
        private void LoadHtmlToWebView(WebView meditationWebView, string contentHtml)
        {
            if (meditationWebView == null)
            {
                return;
            }

            bool isDark = Preferences.Get("app_main_theme", false);

            string bgColor = isDark ? "#080808" : "#FAFAFA";
            string textColor = isDark ? "#F1F1F1" : "#1F1F1F";
            string headingColor = isDark ? "#F1F1F1" : "#1F1F1F";

            string fullHtmlPage = $@"
<!DOCTYPE html>  
<html lang='pl'>  
<head>      
    <meta charset='utf-8'>      
    <meta http-equiv='Content-Security-Policy' content=""script-src 'none'; object-src 'none'; frame-src 'none'; connect-src 'none'; base-uri 'none'; form-action 'none'"">
    <meta name='viewport' content='width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no'>      
    <style>          
        body {{              
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif;              
            font-size: 16px;              
            line-height: 1.6;              
            color: {textColor};              
            padding: 4px;              
            margin: 0;              
            background-color: {bgColor};                              
            text-align: justify;              
            text-justify: inter-word;                              
            -webkit-hyphens: auto;              
            -moz-hyphens: auto;              
            -ms-hyphens: auto;              
            hyphens: auto;
        }}          
        p {{              
            text-align: justify;              
            text-justify: inter-word;              
            margin-top: 0;
            margin-bottom: 12px;
        }}          
        h1, h2, h3 {{               
            color: {headingColor};               
            margin-top: 18px; 
            margin-bottom: 8px;              
            text-align: left;              
            -webkit-hyphens: none !important;              
            -ms-hyphens: none !important;              
            hyphens: none !important;               
            word-break: keep-all; 
        }}
        
        /* Mapowanie czcionek systemowych z edytora Quill */
        .ql-font-arial {{ font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif; }}
        .ql-font-georgia {{ font-family: Georgia, 'Times New Roman', serif; }}
        .ql-font-times {{ font-family: 'Times New Roman', Times, serif; }}
        .ql-font-courier {{ font-family: 'Courier New', Courier, monospace; }}
        .ql-font-trebuchet {{ font-family: 'Trebuchet MS', 'Lucida Sans Unicode', sans-serif; }}
        .ql-font-verdana {{ font-family: Verdana, Geneva, sans-serif; }}

        /* Wyrównania tekstu Quill */
        .ql-align-center {{ text-align: center; }}
        .ql-align-right {{ text-align: right; }}
        .ql-align-justify {{ text-align: justify; }}
    </style>  
</head>  
<body>      
    {contentHtml}  
</body>  
</html>";

            meditationWebView.Source = new HtmlWebViewSource
            {
                Html = fullHtmlPage
            };
        }

        /// <summary>
        /// Obsługuje dotknięcie przycisku przejścia do poprzedniego dnia rozważań pełnego różańca.
        /// Zmniejsza numer dnia w zakresie 1–31 (z zawinięciem do 31) i ponownie generuje karty pięciu tajemnic dla wybranego dnia.
        /// </summary>
        /// <param name="sender">Kontrolka przycisku nawigacji wstecz wywołująca zdarzenie.</param>
        /// <param name="e">Argumenty zdarzenia kliknięcia lub dotknięcia.</param>
        private void PreviousTapped(object sender, EventArgs e)
        {
            if (_isBusy || string.IsNullOrEmpty(_part))
            {
                return;
            }

            if (--date < 1)
            {
                date = 31;
            }

            RenderMysteries();
        }

        /// <summary>
        /// Obsługuje dotknięcie przycisku przejścia do następnego dnia rozważań pełnego różańca.
        /// Zwiększa numer dnia w zakresie 1–31 (z zawinięciem do 1) i odświeża listę rozwijanych kart tajemnic.
        /// </summary>
        /// <param name="sender">Kontrolka przycisku nawigacji w przód wywołująca zdarzenie.</param>
        /// <param name="e">Argumenty zdarzenia kliknięcia lub dotknięcia.</param>
        private void NextTapped(object sender, EventArgs e)
        {
            if (_isBusy || string.IsNullOrEmpty(_part))
            {
                return;
            }

            if (++date > 31)
            {
                date = 1;
            }

            RenderMysteries();
        }

        /// <summary>
        /// Wyszukuje rozważanie dla wskazanego dnia oraz tajemnicy w lokalnym pliku JSON pamięci podręcznej offline.
        /// Zwraca <see langword="null"/>, gdy plik nie istnieje na urządzeniu lub wystąpi błąd odczytu bądź deserializacji.
        /// </summary>
        /// <param name="day">Numer dnia rozważania (1–31) wyszukiwany w zapisanej kolekcji.</param>
        /// <param name="mystery">Pełna nazwa tajemnicy różańcowej określająca plik pamięci podręcznej.</param>
        /// <returns>Znaleziony obiekt <see cref="LocalMeditation"/> lub <see langword="null"/> w razie jego braku w pamięci lokalnej.</returns>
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
        /// Pobiera z serwera komplet rozważań dla podanej tajemnicy różańcowej i zapisuje go w lokalnym pliku JSON.
        /// Umożliwia późniejsze wyświetlanie rozważań tej tajemnicy bez aktywnego połączenia z internetem.
        /// </summary>
        /// <param name="mystery">Pełna nazwa tajemnicy różańcowej, dla której pobierany jest zestaw rozważań.</param>
        /// <returns>Wartość <see langword="true"/> po pomyślnym pobraniu i zapisaniu pliku; w przeciwnym razie <see langword="false"/>.</returns>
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
        /// Buduje pełną ścieżkę lokalnego pliku JSON przechowującego rozważania offline dla podanej tajemnicy.
        /// Zamienia spacje na znaki podkreślenia i ogranicza długość fragmentu nazwy tajemnicy do 20 znaków.
        /// </summary>
        /// <param name="mystery">Pełna nazwa tajemnicy różańcowej wykorzystywana do wygenerowania nazwy pliku.</param>
        /// <returns>Ścieżka do pliku JSON w katalogu <see cref="FileSystem.AppDataDirectory"/>.</returns>
        private string GetFileName(string mystery)
        {
            string safeName = mystery.Replace(" ", "_").Substring(0, Math.Min(mystery.Length, 20));
            return Path.Combine(FileSystem.AppDataDirectory, $"meditations_{safeName}.json");
        }
    }
}
