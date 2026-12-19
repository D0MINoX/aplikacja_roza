using MauiApp1.Models;
using MauiApp1.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1
{
    /// <summary>
    /// Strona główna aplikacji prezentująca interaktywne, animowane menu czterech części różańca oraz pięciu tajemnic każdej części.
    /// Zarządza cyklem miesięcznym rozważań (<see cref="RosaryCycle"/>), dynamiczną zmianą motywu kolorystycznego (<see cref="ThemeManager"/>) oraz siatką kalendarza dni prowadzącą do pełnego widoku rozważania.
    /// </summary>
    public partial class MainPage : ContentPage
    {
        public int date;
        public MeditationsService _meditationService;
        public AuthService _authService;
        public RosaryService _rosaryService;
        private readonly ErrorService _errorService;

        private const double CompletedOpacity = 0.2;

        private static readonly Dictionary<string, List<MysteryItem>> _itemsMap = new()
        {
            ["Radosne"] = new()
            {
                new MysteryItem("Zwiastowanie", "Zwiastowanie Najświętszej Maryi Pannie"),
                new MysteryItem("Nawiedzenie", "Nawiedzenie św. Elżbiety"),
                new MysteryItem("Narodzenie", "Narodzenie Pana Jezusa"),
                new MysteryItem("Ofiarowanie", "Ofiarowanie Pana Jezusa w świątyni"),
                new MysteryItem("Odnalezienie", "Odnalezienie Pana Jezusa w świątyni")
            },
            ["Światła"] = new()
            {
                new MysteryItem("Chrzest", "Chrzest Pana Jezusa w Jordanie"),
                new MysteryItem("Kana", "Objawienie się Pana Jezusa w Kanie Galilejskiej"),
                new MysteryItem("Królestwo", "Głoszenie Królestwa Bożego i wzywanie do nawrócenia"),
                new MysteryItem("Przemienienie", "Przemienienie na górze Tabor"),
                new MysteryItem("Eucharystia", "Ustanowienie Eucharystii")
            },
            ["Bolesne"] = new()
            {
                new MysteryItem("Modlitwa", "Modlitwa Pana Jezusa w Ogrójcu"),
                new MysteryItem("Biczowanie", "Biczowanie Pana Jezusa"),
                new MysteryItem("Ukoronowanie", "Cierniem ukoronowanie Pana Jezusa"),
                new MysteryItem("Dźwiganie krzyża", "Dźwiganie krzyża na Kalwarię"),
                new MysteryItem("Ukrzyżowanie", "Ukrzyżowanie i śmierć Pana Jezusa")
            },
            ["Chwalebne"] = new()
            {
                new MysteryItem("Zmartwychwstanie", "Zmartwychwstanie Pana Jezusa"),
                new MysteryItem("Wniebowstąpienie", "Wniebowstąpienie Pana Jezusa"),
                new MysteryItem("Zesłanie", "Zesłanie Ducha Świętego"),
                new MysteryItem("Wniebowzięcie", "Wniebowzięcie Najświętszej Maryi Panny"),
                new MysteryItem("Ukoronowanie", "Ukoronowanie Najświętszej Maryi Panny na Królową Nieba i Ziemi")
            }
        };

        private static readonly Dictionary<string, List<string>> _imagesMap = new()
        {
            ["Radosne"] = new() { "r1.png", "r2.png", "r3.png", "r4.png", "r5.png" },
            ["Światła"] = new() { "s1.png", "s2.png", "s3.png", "s4.png", "s5.png" },
            ["Bolesne"] = new() { "b1.png", "b2.png", "b3.png", "b4.png", "b5.png" },
            ["Chwalebne"] = new() { "c1.png", "c2.png", "c3.png", "c4.png", "c5.png" }
        };

        private string _selectedPart = null;
        private bool _firstload;
        private bool _resetMenuOnReturn;
        private bool _transitionInProgress;
        private string? _calendarPart;
        private Window? _observedWindow;

        /// <summary>
        /// Inicjalizuje nową instancję strony <see cref="MainPage"/> oraz ładuje definicję wizualną z pliku XAML.
        /// Przypisuje wstrzyknięte serwisy rozważań, uwierzytelniania i róż różańcowych oraz ustawia flagę pierwszego uruchomienia na potrzeby animacji startowej.
        /// </summary>
        /// <param name="meditationService">Serwis odpowiedzialny za pobieranie danych rozważań różańcowych.</param>
        /// <param name="authService">Serwis uwierzytelniania przechowujący token zalogowanego użytkownika.</param>
        /// <param name="rosaryService">Serwis obsługujący operacje związane z różami różańcowymi użytkownika.</param>
        public MainPage(MeditationsService meditationService, AuthService authService, RosaryService rosaryService, ErrorService errorService)
        {
            InitializeComponent();
            _meditationService = meditationService;
            _authService = authService;
            _rosaryService = rosaryService;
            _errorService = errorService;

            UpdateBackgroundImage();

            if (ResetExpiredCalendar())
            {
                _firstload = false;
            }
            else if (TryRestoreCalendar())
            {
                _firstload = false;
                _resetMenuOnReturn = false;
            }
            else
            {
                _firstload = true;
            }
        }

        /// <summary>
        /// Wyszukuje nazwę części różańca, do której należy podana tajemnica.
        /// </summary>
        /// <param name="fullDescription">Pełny opis tajemnicy różańcowej.</param>
        /// <returns>Nazwa części różańca lub <see langword="null"/>, jeśli nie znaleziono dopasowania.</returns>
        internal static string? FindPartForMystery(string? fullDescription)
        {
            if (string.IsNullOrEmpty(fullDescription))
            {
                return null;
            }

            foreach (var (part, mysteries) in _itemsMap)
            {
                if (mysteries.Any(mystery =>
                    string.Equals(mystery.FullDescription, fullDescription, StringComparison.OrdinalIgnoreCase)))
                {
                    return part;
                }
            }

            return null;
        }

        private void UpdateBackgroundImage()
        {
            background.Source = Preferences.Get("app_main_theme", false)
                ? "mainpagebackgrounddark.jpg"
                : "mainpagebackground.png";
        }

        /// <summary>
        /// Metoda cyklu życia wywoływana przy każdym wyświetleniu strony głównej.
        /// Podpina obserwację wznowienia okna aplikacji, ustawia grafikę tła odpowiednią dla motywu jasnego lub ciemnego, weryfikuje ważność cyklu kalendarza oraz uruchamia animację początkową przy pierwszym otwarciu.
        /// </summary>
        protected override async void OnAppearing()
        {
            base.OnAppearing();

            UpdateBackgroundImage();

            if (Window is { } window && _observedWindow == null)
            {
                _observedWindow = window;
                window.Resumed += OnWindowResumed;
            }

            bool expired = ResetExpiredCalendar();
            if (!expired)
            {
                if (!CalendarContainer.IsVisible && TryRestoreCalendar())
                {
                    _resetMenuOnReturn = false;
                }
                else if (_resetMenuOnReturn)
                {
                    _resetMenuOnReturn = false;
                    ResetRosaryMenu();
                }

                string? activePart = CalendarContainer.IsVisible ? _calendarPart : _selectedPart;
                if (!string.IsNullOrEmpty(activePart))
                {
                    ThemeManager.SetTheme(activePart);
                }
            }

            if (string.IsNullOrEmpty(_authService.Token))
            {
                await _authService.CheckAndSetTokenAsync();
            }

            if (Handler?.MauiContext?.Services.GetService<PushNotificationService>() is { } pushService &&
                await pushService.ConsumePendingNavigationAsync())
            {
                return;
            }

            if (expired || CalendarContainer.IsVisible)
            {
                await CrashReportService.PromptAndSendPendingCrashAsync(this, _errorService);
                return;
            }

            bool firstLoad = _firstload;
            _firstload = false;
            if (firstLoad)
            {
                _transitionInProgress = true;
                try
                {
                    await StarterAnimation();
                }
                finally
                {
                    _transitionInProgress = false;
                }
            }

            await CrashReportService.PromptAndSendPendingCrashAsync(this, _errorService);
        }

        /// <summary>
        /// Metoda cyklu życia wywoływana przy opuszczaniu strony głównej.
        /// Odpina subskrypcję zdarzenia <see cref="Window.Resumed"/>, zapobiegając wyciekom referencji i wywołaniom na nieaktywnym widoku.
        /// </summary>
        protected override void OnDisappearing()
        {
            if (_observedWindow is { } window)
            {
                window.Resumed -= OnWindowResumed;
                _observedWindow = null;
            }

            base.OnDisappearing();
        }

        /// <summary>
        /// Obsługuje powrót okna aplikacji z tła na pierwszy plan.
        /// Jeżeli nie trwa żadna animacja przejścia, sprawdza, czy zapisany cykl rozważań wygasł wraz ze zmianą daty i w razie potrzeby resetuje menu.
        /// </summary>
        /// <param name="sender">Obiekt okna aplikacji zgłaszający zdarzenie wznowienia.</param>
        /// <param name="e">Argumenty zdarzenia wznowienia okna.</param>
        private void OnWindowResumed(object? sender, EventArgs e)
        {
            if (!_transitionInProgress)
            {
                ResetExpiredCalendar();
            }
        }

        /// <summary>
        /// Sprawdza w <see cref="RosaryCycle"/>, czy bieżący cykl kalendarza rozważań uległ przeterminowaniu względem dzisiejszej daty.
        /// W przypadku wygaśnięcia czyści stan otwartego kalendarza i przywraca początkowe menu czterech części różańca.
        /// </summary>
        /// <returns>Wartość <see langword="true"/>, jeśli cykl wygasł i menu zostało zresetowane; w przeciwnym razie <see langword="false"/>.</returns>
        private bool ResetExpiredCalendar()
        {
            if (!RosaryCycle.ExpireIfDue(DateTime.Today))
            {
                return false;
            }

            _resetMenuOnReturn = false;
            ResetRosaryMenu();
            return true;
        }

        /// <summary>
        /// Próbuje automatycznie przywrócić widok siatki kalendarza dla ostatnio wybranej tajemnicy różańcowej, jeśli cykl jest nadal ważny.
        /// Odszukuje zapisaną tajemnicę na mapie części różańca, ukrywa przyciski głównego koła i bez animacji otwiera odpowiadający jej kalendarz dni.
        /// </summary>
        /// <returns>Wartość <see langword="true"/>, gdy udało się odnaleźć zapisaną tajemnicę i przywrócić kalendarz; w przeciwnym razie <see langword="false"/>.</returns>
        private bool TryRestoreCalendar()
        {
            if (!RosaryCycle.CanRestore(DateTime.Today))
            {
                return false;
            }

            string savedMystery = RosaryCycle.SavedMystery;
            foreach (var (part, mysteries) in _itemsMap)
            {
                int index = mysteries.FindIndex(mystery =>
                    string.Equals(mystery.FullDescription, savedMystery, StringComparison.OrdinalIgnoreCase));
                if (index < 0)
                {
                    continue;
                }

                ResetRosaryMenu();
                foreach (var partGrid in new[] { Radosne, Swiatla, Bolesne, Chwalebne })
                {
                    partGrid.Opacity = 0;
                    partGrid.InputTransparent = true;
                }

                CenterImage.IsVisible = false;
                RosaryCycle.SelectMystery(savedMystery, DateTime.Today);
                ShowCalendar(part, index, opacity: 1, scale: 1);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Natychmiastowo przywraca domyślny stan wizualny menu głównego bez uruchamiania animacji pośrednich.
        /// Ukrywa kontener kalendarza oraz przyciski pięciu tajemnic, ustawia cztery części różańca w narożnikach wokół centralnej grafiki i odblokowuje ich dotyk.
        /// </summary>
        private void ResetRosaryMenu()
        {
            _selectedPart = null;
            _calendarPart = null;
            CalendarContainer.IsVisible = false;
            CalendarContainer.InputTransparent = false;
            SelectedMysteryPreview.IsVisible = false;
            SelectedMysteryPreview.Opacity = 0;

            foreach (var mystery in new[] { Mystery1, Mystery2, Mystery3, Mystery4, Mystery5 })
            {
                mystery.TranslationX = mystery.TranslationY = 0;
                mystery.Scale = 0.33;
                mystery.Opacity = 0;
            }

            foreach (var (part, label, x, y) in new[]
            {
                (Radosne, RadosneLabel, 100, -100),
                (Swiatla, SwiatlaLabel, 100, 100),
                (Bolesne, BolesneLabel, -100, 100),
                (Chwalebne, ChwalebneLabel, -100, -100)
            })
            {
                part.TranslationX = x;
                part.TranslationY = y;
                part.Scale = 0.66;
                part.Opacity = 1;
                part.InputTransparent = false;
                label.Scale = 1.5;
                label.Opacity = 1;
            }

            CenterImage.Scale = 2;
            CenterImage.Opacity = 1;
            CenterImage.IsVisible = true;
        }

        /// <summary>
        /// Odtwarza płynną animację powitalną przy pierwszym załadowaniu ekranu głównego aplikacji.
        /// Powiększa centralny obraz różańca i równolegle rozsuwa ze środka na cztery strony przyciski części Radosnych, Światła, Bolesnych oraz Chwalebnych.
        /// </summary>
        /// <returns>Zadanie asynchroniczne kończące się wraz z ukończeniem wszystkich animacji startowych.</returns>
        private async Task StarterAnimation()
        {
            foreach (var btn in new[] { Mystery1, Mystery2, Mystery3, Mystery4, Mystery5 })
            {
                btn.TranslationX = btn.TranslationY = 0;
                btn.Scale = 0.33;
                btn.Opacity = 0;
            }

            foreach (var btn in new[] { Radosne, Swiatla, Bolesne, Chwalebne })
            {
                btn.TranslationX = btn.TranslationY = 0;
                btn.Opacity = 0;
                btn.Scale = 0.33;
            }

            foreach (var btn in new[] { RadosneLabel, SwiatlaLabel, BolesneLabel, ChwalebneLabel })
            {
                btn.Scale = 0.33;
                btn.Opacity = 1;
            }

            if (!CenterImage.IsVisible)
            {
                CenterImage.IsVisible = true;
                await CenterImage.FadeToAsync(1, 400, Easing.SinInOut);
            }

            await Task.Delay(750);
            var b1Fade = Radosne.FadeToAsync(1, 500, Easing.SinInOut);
            var b2Fade = Swiatla.FadeToAsync(1, 500, Easing.SinInOut);
            var b3Fade = Bolesne.FadeToAsync(1, 500, Easing.SinInOut);
            var b4Fade = Chwalebne.FadeToAsync(1, 500, Easing.SinInOut);

            var img = CenterImage.ScaleToAsync(2, 500, Easing.SinInOut);

            var b1 = Radosne.TranslateToAsync(+100, -100, 750, Easing.SinInOut);
            var b1Scale = Radosne.ScaleToAsync(0.66, 750, Easing.SinInOut);
            var b1LabelScale = RadosneLabel.ScaleToAsync(1.5, 750, Easing.SinInOut);

            var b2 = Swiatla.TranslateToAsync(+100, +100, 750, Easing.SinInOut);
            var b2Scale = Swiatla.ScaleToAsync(0.66, 750, Easing.SinInOut);
            var b2LabelScale = SwiatlaLabel.ScaleToAsync(1.5, 750, Easing.SinInOut);

            var b3 = Bolesne.TranslateToAsync(-100, +100, 750, Easing.SinInOut);
            var b3Scale = Bolesne.ScaleToAsync(0.66, 750, Easing.SinInOut);
            var b3LabelScale = BolesneLabel.ScaleToAsync(1.5, 750, Easing.SinInOut);

            var b4 = Chwalebne.TranslateToAsync(-100, -100, 750, Easing.SinInOut);
            var b4Scale = Chwalebne.ScaleToAsync(0.66, 750, Easing.SinInOut);
            var b4LabelScale = ChwalebneLabel.ScaleToAsync(1.5, 750, Easing.SinInOut);

            var logo = CenterImage.FadeToAsync(1, 400, Easing.SinInOut);
            CenterImage.IsVisible = true;

            await Task.WhenAll(
                logo, img, b1, b1Scale, b2, b2Scale, b3, b3Scale, b4, b4Scale,
                b1Fade, b2Fade, b3Fade, b4Fade, b1LabelScale, b2LabelScale, b3LabelScale, b4LabelScale);
        }

        /// <summary>
        /// Obsługuje dotknięcie jednego z czterech kafelków części różańca na kole głównym.
        /// Ignoruje zdarzenie podczas trwającej animacji lub otwartego kalendarza, a w przeciwnym razie rozwija lub zwija tajemnice wybranej części.
        /// </summary>
        /// <param name="sender">Kontrolka <see cref="Grid"/> reprezentująca dotkniętą część różańca.</param>
        /// <param name="e">Argumenty zdarzenia dotknięcia zawierające w <c>Parameter</c> nazwę części różańca.</param>
        private async void RosaryPart_Tapped(object sender, TappedEventArgs e)
        {
            if (sender is not Grid partGrid || e.Parameter is not string partName ||
                CalendarContainer.IsVisible || _transitionInProgress)
            {
                return;
            }

            ResetExpiredCalendar();
            await RunTransitionAsync(() => ToggleRosaryPartAsync(partGrid, partName));
        }

        /// <summary>
        /// Uruchamia przekazaną asynchroniczną operację przejścia wizualnego pod ochroną flagi blokady <c>_transitionInProgress</c>.
        /// Zapobiega nakładaniu się na siebie konkurencyjnych animacji wywoływanych szybkimi dotknięciami użytkownika.
        /// </summary>
        /// <param name="transition">Delegat zwracający zadanie asynchroniczne animacji przejścia do wykonania.</param>
        /// <returns>Zadanie asynchroniczne reprezentujące cały czas trwania chronionego przejścia.</returns>
        private async Task RunTransitionAsync(Func<Task> transition)
        {
            _transitionInProgress = true;
            try
            {
                await transition();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"RunTransitionAsync error: {ex}");
                CrashReportService.SaveCrash("MainPage.RunTransitionAsync", ex);
            }
            finally
            {
                _transitionInProgress = false;
            }
        }

        /// <summary>
        /// Przełącza widok wskazanej części różańca pomiędzy stanem zwiniętym (cztery części w narożnikach) a rozwiniętym (wybrana część w centrum otoczona pięcioma tajemnicami).
        /// Zarządza przezroczystością pozostałych części, widocznością obrazu centralnego oraz aktywacją palety kolorystycznej wybranej części w <see cref="ThemeManager"/>.
        /// </summary>
        /// <param name="s">Kontener <see cref="Grid"/> wybranej części różańca poddawany transformacji.</param>
        /// <param name="partName">Nazwa wybranej części różańca (<c>Radosne</c>, <c>Światła</c>, <c>Bolesne</c> lub <c>Chwalebne</c>).</param>
        /// <returns>Zadanie asynchroniczne trwające do zakończenia animacji rozwijania lub zwijania części.</returns>
        private async Task ToggleRosaryPartAsync(Grid s, string partName)
        {
            if (_selectedPart == partName)
            {
                await CloseMysteryAnimation();

                Radosne.InputTransparent = false;
                Swiatla.InputTransparent = false;
                Bolesne.InputTransparent = false;
                Chwalebne.InputTransparent = false;

                var scale = s.ScaleToAsync(0.66, 750, Easing.SinInOut);
                Task t, o1, o2, o3, labelScale, labelFade;

                switch (partName)
                {
                    case "Radosne":
                        t = s.TranslateToAsync(+100, -100, 750, Easing.SinInOut);
                        o1 = Swiatla.FadeToAsync(1, 750, Easing.SinInOut);
                        o2 = Bolesne.FadeToAsync(1, 750, Easing.SinInOut);
                        o3 = Chwalebne.FadeToAsync(1, 750, Easing.SinInOut);
                        labelScale = RadosneLabel.ScaleToAsync(1.5, 750, Easing.SinInOut);
                        labelFade = RadosneLabel.FadeToAsync(1, 750, Easing.SinInOut);
                        break;
                    case "Światła":
                        t = s.TranslateToAsync(+100, +100, 750, Easing.SinInOut);
                        o1 = Radosne.FadeToAsync(1, 750, Easing.SinInOut);
                        o2 = Bolesne.FadeToAsync(1, 750, Easing.SinInOut);
                        o3 = Chwalebne.FadeToAsync(1, 750, Easing.SinInOut);
                        labelScale = SwiatlaLabel.ScaleToAsync(1.5, 750, Easing.SinInOut);
                        labelFade = SwiatlaLabel.FadeToAsync(1, 750, Easing.SinInOut);
                        break;
                    case "Bolesne":
                        t = s.TranslateToAsync(-100, +100, 750, Easing.SinInOut);
                        o1 = Radosne.FadeToAsync(1, 750, Easing.SinInOut);
                        o2 = Swiatla.FadeToAsync(1, 750, Easing.SinInOut);
                        o3 = Chwalebne.FadeToAsync(1, 750, Easing.SinInOut);
                        labelScale = BolesneLabel.ScaleToAsync(1.5, 750, Easing.SinInOut);
                        labelFade = BolesneLabel.FadeToAsync(1, 750, Easing.SinInOut);
                        break;
                    case "Chwalebne":
                    default:
                        t = s.TranslateToAsync(-100, -100, 750, Easing.SinInOut);
                        o1 = Radosne.FadeToAsync(1, 750, Easing.SinInOut);
                        o2 = Swiatla.FadeToAsync(1, 750, Easing.SinInOut);
                        o3 = Bolesne.FadeToAsync(1, 750, Easing.SinInOut);
                        labelScale = ChwalebneLabel.ScaleToAsync(1.5, 750, Easing.SinInOut);
                        labelFade = ChwalebneLabel.FadeToAsync(1, 750, Easing.SinInOut);
                        break;
                }

                await Task.WhenAll(scale, t, o1, o2, o3, labelScale, labelFade);
                _selectedPart = null;

                if (!CenterImage.IsVisible)
                {
                    CenterImage.IsVisible = true;
                    await CenterImage.FadeToAsync(1, 400, Easing.SinInOut);
                }
            }
            else if (_selectedPart != null)
            {
                return;
            }
            else
            {
                Task scale = s.ScaleToAsync(1, 750, Easing.SinInOut);
                Task t = s.TranslateToAsync(0, 30, 750, Easing.SinInOut);
                Task o1, o2, o3, labelScale, labelFade;
                Border border = null;

                Radosne.InputTransparent = true;
                Swiatla.InputTransparent = true;
                Bolesne.InputTransparent = true;
                Chwalebne.InputTransparent = true;

                switch (partName)
                {
                    case "Radosne":
                        Radosne.InputTransparent = false;
                        border = RadosneBorder;
                        o1 = Swiatla.FadeToAsync(0, 750, Easing.SinInOut);
                        o2 = Bolesne.FadeToAsync(0, 750, Easing.SinInOut);
                        o3 = Chwalebne.FadeToAsync(0, 750, Easing.SinInOut);
                        labelScale = RadosneLabel.ScaleToAsync(1, 750, Easing.SinInOut);
                        labelFade = RadosneLabel.FadeToAsync(0, 750, Easing.SinInOut);
                        break;
                    case "Światła":
                        Swiatla.InputTransparent = false;
                        border = SwiatlaBorder;
                        o1 = Radosne.FadeToAsync(0, 750, Easing.SinInOut);
                        o2 = Bolesne.FadeToAsync(0, 750, Easing.SinInOut);
                        o3 = Chwalebne.FadeToAsync(0, 750, Easing.SinInOut);
                        labelScale = SwiatlaLabel.ScaleToAsync(1, 750, Easing.SinInOut);
                        labelFade = SwiatlaLabel.FadeToAsync(0, 750, Easing.SinInOut);
                        break;
                    case "Bolesne":
                        Bolesne.InputTransparent = false;
                        border = BolesneBorder;
                        o1 = Radosne.FadeToAsync(0, 750, Easing.SinInOut);
                        o2 = Swiatla.FadeToAsync(0, 750, Easing.SinInOut);
                        o3 = Chwalebne.FadeToAsync(0, 750, Easing.SinInOut);
                        labelScale = BolesneLabel.ScaleToAsync(1, 750, Easing.SinInOut);
                        labelFade = BolesneLabel.FadeToAsync(0, 750, Easing.SinInOut);
                        break;
                    case "Chwalebne":
                    default:
                        Chwalebne.InputTransparent = false;
                        border = ChwalebneBorder;
                        o1 = Radosne.FadeToAsync(0, 750, Easing.SinInOut);
                        o2 = Swiatla.FadeToAsync(0, 750, Easing.SinInOut);
                        o3 = Bolesne.FadeToAsync(0, 750, Easing.SinInOut);
                        labelScale = ChwalebneLabel.ScaleToAsync(1, 750, Easing.SinInOut);
                        labelFade = ChwalebneLabel.FadeToAsync(0, 750, Easing.SinInOut);
                        break;
                }

                if (CenterImage.IsVisible)
                {
                    await CenterImage.FadeToAsync(0, 400, Easing.SinInOut);
                    CenterImage.IsVisible = false;
                }

                await Task.WhenAll(scale, t, o1, o2, o3, labelScale, labelFade);
                _selectedPart = partName;
                ThemeManager.SetTheme(partName);
                await ShowMysteryAnimation(border);
            }
        }

        /// <summary>
        /// Aktualizuje źródła grafik oraz skrócone podpisy pięciu kontrolek tajemnic odpowiednio do aktualnie wybranej części różańca (<c>_selectedPart</c>).
        /// Wywoływana bezpośrednio przed rozpoczęciem animacji rozsuwania kółek tajemnic.
        /// </summary>
        private void SetImageAndLabel()
        {
            Mystery1Image.Source = _imagesMap[_selectedPart][0];
            Mystery2Image.Source = _imagesMap[_selectedPart][1];
            Mystery3Image.Source = _imagesMap[_selectedPart][2];
            Mystery4Image.Source = _imagesMap[_selectedPart][3];
            Mystery5Image.Source = _imagesMap[_selectedPart][4];

            Mystery1Label.Text = _itemsMap[_selectedPart][0].ShortLabel;
            Mystery2Label.Text = _itemsMap[_selectedPart][1].ShortLabel;
            Mystery3Label.Text = _itemsMap[_selectedPart][2].ShortLabel;
            Mystery4Label.Text = _itemsMap[_selectedPart][3].ShortLabel;
            Mystery5Label.Text = _itemsMap[_selectedPart][4].ShortLabel;
        }

        /// <summary>
        /// Odszukuje indeks aktualnie zapisanej w <see cref="RosaryCycle"/> tajemnicy na liście tajemnic należących do podanej części różańca.
        /// Pozwala wizualnie przygasić wcześniejsze tajemnice jako już zrealizowane w ramach danej części.
        /// </summary>
        /// <param name="part">Nazwa części różańca, w której wyszukiwana jest zapisana tajemnica.</param>
        /// <returns>Zero-bazowy indeks znalezionej tajemnicy (0–4) lub <c>-1</c>, jeśli zapisana tajemnica nie należy do tej części.</returns>
        private int GetSavedMysteryIndex(string part)
        {
            var savedMystery = RosaryCycle.SavedMystery;
            return _itemsMap[part].FindIndex(item =>
                string.Equals(item.FullDescription, savedMystery, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Oblicza pozycje na okręgu i animuje równoczesne rozsunięcie pięciu przycisków tajemnic wokół centralnego kafelka wybranej części różańca.
        /// Tajemnice poprzedzające aktualnie zapisaną w cyklu otrzymują zmniejszoną przezroczystość (<see cref="CompletedOpacity"/>).
        /// </summary>
        /// <param name="s">Kontrolka obramowania aktywnej części różańca używana do wyznaczenia środka i promienia okręgu.</param>
        /// <returns>Zadanie asynchroniczne kończące się po pełnym rozmieszczeniu wszystkich pięciu tajemnic.</returns>
        private async Task ShowMysteryAnimation(Border s)
        {
            SetImageAndLabel();

            var animationTasks = new List<Task>();
            var btn = Mystery1.Children.OfType<Border>().FirstOrDefault();
            double btnSize = btn.Width;
            double radius = s.Width / 2 + 80;
            double center = s.Width / 2;
            double angleOffset = -2 * Math.PI / 5 - Math.PI / 10;
            int i = 0;
            int savedIndex = GetSavedMysteryIndex(_selectedPart);

            foreach (var layout in new[] { Mystery1, Mystery2, Mystery3, Mystery4, Mystery5 })
            {
                var lbl = layout.Children.OfType<Label>().FirstOrDefault();
                lbl.Scale = 1;
                layout.Opacity = 0;

                double angle = i * 2 * Math.PI / 5 + angleOffset;
                double tx = center + radius * Math.Cos(angle) - btnSize / 2;
                double ty = center + radius * Math.Sin(angle) - btnSize / 2 + 20;

                Task btnTranslate = layout.TranslateToAsync(tx, ty, 750, Easing.SinInOut);
                Task btnFade = layout.FadeToAsync(i < savedIndex ? CompletedOpacity : 1, 750, Easing.SinInOut);
                Task btnScale = layout.ScaleToAsync(0.66, 750, Easing.SinInOut);
                animationTasks.Add(btnTranslate);
                animationTasks.Add(btnFade);
                animationTasks.Add(btnScale);

                Task lblScale = lbl.ScaleToAsync(1.5, 750, Easing.SinInOut);
                Task lblTranslate = lbl.TranslateToAsync(0, -5, 750, Easing.SinInOut);
                animationTasks.Add(lblScale);
                animationTasks.Add(lblTranslate);
                i++;
            }

            await Task.WhenAll(animationTasks);
        }

        /// <summary>
        /// Animuje równoczesne wsunięcie, pomniejszenie i wygaszenie wszystkich pięciu przycisków tajemnic z powrotem do środka ekranu.
        /// Wywoływana podczas zamykania wybranej części różańca i powrotu do widoku czterech głównych części.
        /// </summary>
        /// <returns>Zadanie asynchroniczne kończące się wraz z ukryciem wszystkich kontrolek tajemnic.</returns>
        private async Task CloseMysteryAnimation()
        {
            var animationTasks = new List<Task>();

            foreach (var layout in new[] { Mystery1, Mystery2, Mystery3, Mystery4, Mystery5 })
            {
                Task btnTranslate = layout.TranslateToAsync(0, 0, 750, Easing.SinInOut);
                Task btnFade = layout.FadeToAsync(0, 750, Easing.SinInOut);
                Task btnScale = layout.ScaleToAsync(0.33, 750, Easing.SinInOut);
                animationTasks.Add(btnTranslate);
                animationTasks.Add(btnFade);
                animationTasks.Add(btnScale);

                Label lbl = layout.Children.OfType<Label>().FirstOrDefault();
                Task lblScale = lbl.ScaleToAsync(1.5, 750, Easing.SinInOut);
                animationTasks.Add(lblScale);
            }

            await Task.WhenAll(animationTasks);
        }

        /// <summary>
        /// Obsługuje dotknięcie jednej z pięciu tajemnic różańcowych rozmieszczonych na okręgu.
        /// Odczytuje numer tajemnicy (1–5) z parametru zdarzenia i inicjuje płynne przejście do widoku siatki dni kalendarza.
        /// </summary>
        /// <param name="sender">Kontrolka reprezentująca dotkniętą tajemnicę różańcową.</param>
        /// <param name="e">Argumenty zdarzenia dotknięcia zawierające numer wybranej tajemnicy w <c>Parameter</c>.</param>
        private async void Mystery_Tapped(object sender, TappedEventArgs e)
        {
            if (_selectedPart == null || _transitionInProgress || CalendarContainer.IsVisible)
            {
                return;
            }

            if (ResetExpiredCalendar())
            {
                return;
            }

            int mysteryNumber = int.Parse(e.Parameter.ToString());
            await RunTransitionAsync(() => OpenCalendarAsync(mysteryNumber - 1));
        }

        /// <summary>
        /// Wygasza koło tajemnic oraz aktywną część różańca, rejestruje wybór nowej tajemnicy w <see cref="RosaryCycle"/> i animuje pojawienie się kalendarza dni.
        /// Przygotowuje nagłówek wybranej tajemnicy oraz kafelki dni od wprowadzenia (0) przez dni 1–30 aż do dodatku (31).
        /// </summary>
        /// <param name="index">Zero-bazowy indeks wybranej tajemnicy (0–4) w obrębie aktualnej części różańca.</param>
        /// <returns>Zadanie asynchroniczne reprezentujące pełną animację przejścia do widoku kalendarza.</returns>
        private async Task OpenCalendarAsync(int index)
        {
            string part = _selectedPart;
            string newMystery = _itemsMap[part][index].FullDescription;

            var hideTasks = new List<Task>();

            foreach (var layout in new[] { Mystery1, Mystery2, Mystery3, Mystery4, Mystery5 })
            {
                hideTasks.Add(layout.FadeToAsync(0, 300, Easing.SinInOut));
                hideTasks.Add(layout.ScaleToAsync(0.33, 300, Easing.SinInOut));
            }

            Grid activeRosaryGrid = _selectedPart switch
            {
                "Radosne" => Radosne,
                "Światła" => Swiatla,
                "Bolesne" => Bolesne,
                "Chwalebne" => Chwalebne,
                _ => null
            };

            if (activeRosaryGrid != null)
            {
                hideTasks.Add(activeRosaryGrid.FadeToAsync(0, 300, Easing.SinInOut));
            }

            if (CenterImage.IsVisible)
            {
                hideTasks.Add(CenterImage.FadeToAsync(0, 300, Easing.SinInOut));
            }

            await Task.WhenAll(hideTasks);
            CenterImage.IsVisible = false;

            RosaryCycle.SelectMystery(newMystery, DateTime.Today);
            ShowCalendar(part, index, opacity: 0, scale: 0.8);

            await Task.WhenAll(
                CalendarContainer.FadeToAsync(1, 450, Easing.SinInOut),
                CalendarContainer.ScaleToAsync(1, 450, Easing.SinInOut));
        }

        /// <summary>
        /// Ustawia motyw kolorystyczny, ikonę i etykietę podglądu wybranej tajemnicy, buduje siatkę przycisków dni i uwidacznia kontener kalendarza.
        /// Przyjmuje początkowe wartości krycia i skali, dzięki czemu może służyć zarówno do płynnej animacji otwarcia, jak i natychmiastowego przywrócenia stanu.
        /// </summary>
        /// <param name="part">Nazwa części różańca, do której należy wyświetlana tajemnica.</param>
        /// <param name="index">Zero-bazowy indeks tajemnicy w obrębie wskazanej części różańca.</param>
        /// <param name="opacity">Początkowa wartość przezroczystości kontenera <c>CalendarContainer</c>.</param>
        /// <param name="scale">Początkowy współczynnik skali kontenera <c>CalendarContainer</c>.</param>
        private void ShowCalendar(string part, int index, double opacity, double scale)
        {
            _calendarPart = part;
            ThemeManager.SetTheme(part);
            SelectedMysteryImage.Source = _imagesMap[part][index];
            SelectedMysteryLabel.Text = _itemsMap[part][index].ShortLabel;
            GenerateCalendarGrid();

            SelectedMysteryPreview.IsVisible = true;
            SelectedMysteryPreview.Opacity = 1;
            SelectedMysteryPreview.Scale = 0.8;

            CalendarContainer.Opacity = opacity;
            CalendarContainer.Scale = scale;
            CalendarContainer.InputTransparent = false;
            CalendarContainer.IsVisible = true;
        }

        /// <summary>
        /// Obsługuje dotknięcie przycisku powrotu z widoku siatki kalendarza do widoku koła pięciu tajemnic.
        /// Sprawdza brak trwającej animacji oraz ważność cyklu, po czym uruchamia animowane zamknięcie kalendarza.
        /// </summary>
        /// <param name="sender">Kontrolka przycisku powrotu nad siatką kalendarza.</param>
        /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
        private async void OnBackToMysteries_Tapped(object sender, TappedEventArgs e)
        {
            if (!_transitionInProgress && CalendarContainer.IsVisible && !ResetExpiredCalendar())
            {
                await RunTransitionAsync(CloseCalendarAsync);
            }
        }

        /// <summary>
        /// Przechwytuje naciśnięcie sprzętowego lub systemowego przycisku Wstecz na urządzeniu.
        /// Jeżeli otwarty jest kalendarz lub rozwinięta jest część różańca, cofa interfejs o jeden poziom zamiast opuszczać stronę główną.
        /// </summary>
        /// <returns>Wartość <see langword="true"/>, jeśli cofnięcie zostało obsłużone wewnątrz widoku strony; w przeciwnym razie wynik bazowej obsługi nawigacji.</returns>
        protected override bool OnBackButtonPressed() => TryGoBack() || base.OnBackButtonPressed();

        /// <summary>
        /// Obsługuje gest przesunięcia palcem wstecz (swipe) na ekranie głównym.
        /// Wywołuje logikę cofania otwartego widoku kalendarza lub rozwiniętego koła tajemnic.
        /// </summary>
        /// <param name="sender">Element interfejsu rejestrujący gest przesunięcia.</param>
        /// <param name="e">Argumenty zdarzenia przesunięcia określające kierunek gestu.</param>
        private void Back_Swiped(object sender, SwipedEventArgs e) => TryGoBack();

        /// <summary>
        /// Realizuje wspólną logikę cofania o jeden poziom w hierarchii interaktywnego menu strony głównej.
        /// Zamyka otwarty kalendarz dni do widoku tajemnic lub zwija wybraną część różańca z powrotem do menu czterech części.
        /// </summary>
        /// <returns>Wartość <see langword="true"/>, gdy wykonano lub zablokowano wewnętrzne cofnięcie widoku; <see langword="false"/>, gdy menu znajduje się już na najwyższym poziomie.</returns>
        private bool TryGoBack()
        {
            if (_transitionInProgress || ResetExpiredCalendar())
            {
                return true;
            }

            if (CalendarContainer.IsVisible)
            {
                _ = RunTransitionAsync(CloseCalendarAsync);
            }
            else if (_selectedPart is { } part)
            {
                _ = RunTransitionAsync(() => ToggleRosaryPartAsync(GetPartGrid(part), part));
            }
            else
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Zwraca referencję do kontrolki <see cref="Grid"/> odpowiadającej podanej nazwie części różańca.
        /// Służy do programowego odtwarzania animacji wybranej części przy cofaniu z widoku kalendarza.
        /// </summary>
        /// <param name="part">Nazwa części różańca (<c>Radosne</c>, <c>Światła</c>, <c>Bolesne</c> lub <c>Chwalebne</c>).</param>
        /// <returns>Kontrolka <see cref="Grid"/> reprezentująca wskazaną część różańca na ekranie głównym.</returns>
        private Grid GetPartGrid(string part) => part switch
        {
            "Radosne" => Radosne,
            "Światła" => Swiatla,
            "Bolesne" => Bolesne,
            "Chwalebne" => Chwalebne,
            _ => throw new ArgumentOutOfRangeException(nameof(part))
        };

        /// <summary>
        /// Animuje wygaszenie i pomniejszenie siatki kalendarza, a następnie przywraca na ekran widok pięciu tajemnic wybranej części różańca.
        /// Uwzględnia przypadek, w którym kalendarz został odtworzony bezpośrednio przy starcie strony bez wcześniejszego rozwinięcia części.
        /// </summary>
        /// <returns>Zadanie asynchroniczne trwające do pełnego zamknięcia kalendarza i przywrócenia menu tajemnic.</returns>
        private async Task CloseCalendarAsync()
        {
            await Task.WhenAll(
                CalendarContainer.FadeToAsync(0, 250, Easing.SinInOut),
                CalendarContainer.ScaleToAsync(0.66, 250, Easing.SinInOut));

            CalendarContainer.IsVisible = false;
            SelectedMysteryPreview.IsVisible = false;

            if (_selectedPart == null)
            {
                string? part = _calendarPart;
                ResetRosaryMenu();
                if (part != null)
                {
                    await ToggleRosaryPartAsync(GetPartGrid(part), part);
                }

                return;
            }

            Grid activeRosaryGrid = _selectedPart switch
            {
                "Radosne" => Radosne,
                "Światła" => Swiatla,
                "Bolesne" => Bolesne,
                "Chwalebne" => Chwalebne,
                _ => null
            };

            var showMenuTasks = new List<Task>();
            if (activeRosaryGrid != null)
            {
                showMenuTasks.Add(activeRosaryGrid.FadeToAsync(1, 250, Easing.SinInOut));
            }

            showMenuTasks.Add(CenterImage.FadeToAsync(1, 250, Easing.SinInOut));

            int savedIndex = GetSavedMysteryIndex(_selectedPart);
            var layouts = new[] { Mystery1, Mystery2, Mystery3, Mystery4, Mystery5 };
            for (int i = 0; i < layouts.Length; i++)
            {
                var layout = layouts[i];
                layout.Scale = 0.66;
                showMenuTasks.Add(layout.FadeToAsync(i < savedIndex ? CompletedOpacity : 1, 300, Easing.SinInOut));
            }

            await Task.WhenAll(showMenuTasks);
        }

        /// <summary>
        /// Obsługuje dotknięcie przycisku przejścia do sekcji wspólnotowej róży różańcowej użytkownika.
        /// Na podstawie roli z tokenu JWT kieruje administratorów i zelatorów głównych do listy róż (<c>MyRosariesList</c>), członków przypisanych do róży do jej widoku (<c>MyRosaryGroup</c>), a pozostałych do wyboru parafii (<c>SelectParish</c>).
        /// </summary>
        /// <param name="sender">Kontrolka przycisku grupy różańcowej wywołująca zdarzenie.</param>
        /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
        private async void MyRosaryGroup_Tapped(object sender, TappedEventArgs e)
        {
            if (string.IsNullOrEmpty(_authService.Token))
            {
                return;
            }

            var handler = new JwtSecurityTokenHandler();
            var jsonToken = handler.ReadJwtToken(_authService.Token);
            var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
            int userRole = int.Parse(roleClaim?.Value ?? "5");

            if (userRole == 0 || userRole == 1)
            {
                await Shell.Current.GoToAsync("MyRosariesList");
            }
            else
            {
                var IdClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
                if (IdClaim != null && int.TryParse(IdClaim.Value, out int Id))
                {
                    int rosaryId;
                    List<RosaryInfo> rosaryInfos = await _rosaryService.GetUserRosariesAsync(Id);
                    if (rosaryInfos != null && rosaryInfos.Count == 1)
                    {
                        rosaryId = rosaryInfos[0].Id;
                        var navigationParameter = new Dictionary<string, object>
                        {
                            { "RosaryId", rosaryId.ToString() },
                            { "UserRole", userRole }
                        };
                        await Shell.Current.GoToAsync("MyRosaryGroup", navigationParameter);
                    }
                    else
                    {
                        await Shell.Current.GoToAsync("SelectParish", new Dictionary<string, object> { { "UserId", Id } });
                    }
                }
            }
        }

        /// <summary>
        /// Dynamicznie generuje zawartość siatki <c>CalendarGrid</c> dla aktualnie wybranej tajemnicy różańcowej.
        /// Tworzy pełnowierszowy przycisk <c>Wprowadzenie</c> (dzień 0), sześciokolumnową siatkę dni 1–30 oraz dolny przycisk <c>Dodatek</c> (dzień 31), przygaszając kafelki dni oznaczonych już jako ukończone.
        /// </summary>
        private void GenerateCalendarGrid()
        {
            CalendarGrid.Children.Clear();

            int columnsCount = 6;
            int lastDate = RosaryCycle.CompletedDay(Preferences.Default.Get("LastMystery", string.Empty));

            // =========================
            // WPROWADZENIE - cały wiersz
            // =========================

            var borderWprowadzenie = new Border
            {
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
            };

            if (App.Current.Resources.TryGetValue("AppCalendarDayButton", out var borderStyleWprowadzenie))
            {
                borderWprowadzenie.Style = (Style)borderStyleWprowadzenie;
            }

            var labelWprowadzenie = new Label
            {
                Text = "Wprowadzenie",
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            };

            if (App.Current.Resources.TryGetValue("AppCalendarDayLabel", out var labelStyleWprowadzenie))
            {
                labelWprowadzenie.Style = (Style)labelStyleWprowadzenie;
            }

            borderWprowadzenie.Content = labelWprowadzenie;

            if (lastDate >= 0)
            {
                borderWprowadzenie.Opacity = CompletedOpacity;
            }

            var tapGestureWprowadzenie = new TapGestureRecognizer();

            tapGestureWprowadzenie.Tapped += async (s, e) =>
            {
                await borderWprowadzenie.ScaleToAsync(0.9, 50, Easing.Linear);
                await borderWprowadzenie.ScaleToAsync(1.0, 50, Easing.Linear);

                HandleDaySelection(0);
            };

            borderWprowadzenie.GestureRecognizers.Add(tapGestureWprowadzenie);

            Grid.SetRow(borderWprowadzenie, 0);
            Grid.SetColumn(borderWprowadzenie, 0);
            Grid.SetColumnSpan(borderWprowadzenie, 6);

            CalendarGrid.Children.Add(borderWprowadzenie);

            // =========================
            // DNI 1 - 30
            // =========================

            for (int dayNumber = 1; dayNumber <= 30; dayNumber++)
            {
                int index = dayNumber - 1;

                int row = (index / columnsCount) + 1;
                int col = index % columnsCount;

                var border = new Border
                {
                    HorizontalOptions = LayoutOptions.Fill,
                    VerticalOptions = LayoutOptions.Fill,
                };

                if (App.Current.Resources.TryGetValue("AppCalendarDayButton", out var borderStyle))
                {
                    border.Style = (Style)borderStyle;
                }

                var label = new Label
                {
                    Text = dayNumber.ToString(),
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions = LayoutOptions.Center
                };

                if (App.Current.Resources.TryGetValue("AppCalendarDayLabel", out var labelStyle))
                {
                    label.Style = (Style)labelStyle;
                }

                border.Content = label;

                if (dayNumber <= lastDate)
                {
                    border.Opacity = CompletedOpacity;
                }

                int selectedDay = dayNumber;

                var tapGesture = new TapGestureRecognizer();

                tapGesture.Tapped += async (s, e) =>
                {
                    try
                    {
                        await border.ScaleToAsync(0.9, 50, Easing.Linear);
                        await border.ScaleToAsync(1.0, 50, Easing.Linear);

                        HandleDaySelection(selectedDay);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"Calendar day tap error: {ex}");
                        CrashReportService.SaveCrash("MainPage.DayTap", ex);
                    }
                };

                border.GestureRecognizers.Add(tapGesture);

                Grid.SetRow(border, row);
                Grid.SetColumn(border, col);

                CalendarGrid.Children.Add(border);
            }

            // =========================
            // DODATEK - dzień 31
            // cały dolny wiersz
            // =========================

            int dodatekDay = 31;

            // 30 dni / 6 kolumn = 5 wierszy
            // Wprowadzenie = row 0
            // Dni = row 1-5
            // Dodatek = row 6
            int dodatekRow = 6;

            var borderDodatek = new Border
            {
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
            };

            if (App.Current.Resources.TryGetValue("AppCalendarDayButton", out var borderStyleDodatek))
            {
                borderDodatek.Style = (Style)borderStyleDodatek;
            }

            var labelDodatek = new Label
            {
                Text = "Dodatek",
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            };

            if (App.Current.Resources.TryGetValue("AppCalendarDayLabel", out var labelStyleDodatek))
            {
                labelDodatek.Style = (Style)labelStyleDodatek;
            }

            borderDodatek.Content = labelDodatek;

            if (dodatekDay <= lastDate)
            {
                borderDodatek.Opacity = CompletedOpacity;
            }

            var tapGestureDodatek = new TapGestureRecognizer();

            tapGestureDodatek.Tapped += async (s, e) =>
            {
                try
                {
                    await borderDodatek.ScaleToAsync(0.9, 50, Easing.Linear);
                    await borderDodatek.ScaleToAsync(1.0, 50, Easing.Linear);

                    HandleDaySelection(31);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Calendar dodatek tap error: {ex}");
                    CrashReportService.SaveCrash("MainPage.DodatekTap", ex);
                }
            };

            borderDodatek.GestureRecognizers.Add(tapGestureDodatek);

            Grid.SetRow(borderDodatek, 6);
            Grid.SetColumn(borderDodatek, 0);
            Grid.SetColumnSpan(borderDodatek, 6);

            CalendarGrid.Children.Add(borderDodatek);
        }

        /// <summary>
        /// Obsługuje wybór konkretnego kafelka dnia z siatki kalendarza rozważań.
        /// Weryfikuje aktywność kalendarza i brak trwającej animacji, a następnie uruchamia chronione przejście otwierające treść rozważania.
        /// </summary>
        /// <param name="wybranyDzien">Numer wybranego dnia cyklu (0 dla wprowadzenia, 1–30 dla dni miesiąca, 31 dla dodatku).</param>
        private async void HandleDaySelection(int wybranyDzien)
        {
            if (!CalendarContainer.IsVisible || CalendarContainer.InputTransparent ||
                _transitionInProgress || ResetExpiredCalendar())
            {
                return;
            }

            await RunTransitionAsync(() => OpenDayAsync(wybranyDzien));
        }

        /// <summary>
        /// Zapisuje wybrany dzień rozważania w <see cref="RosaryCycle"/>, animuje zamknięcie kontenera kalendarza i nawiguje do strony <c>FullMeditation</c>.
        /// Ustawia również flagę zresetowania menu na wypadek wygaśnięcia cyklu przed powrotem użytkownika na ekran główny.
        /// </summary>
        /// <param name="day">Numer dnia cyklu różańcowego (0–31), który ma zostać otwarty w widoku pełnego rozważania.</param>
        /// <returns>Zadanie asynchroniczne reprezentujące animację zamknięcia kalendarza i nawigację Shell.</returns>
        private async Task OpenDayAsync(int day)
        {
            CalendarContainer.InputTransparent = true;
            this.date = day;
            RosaryCycle.SelectDay(date, DateTime.Today);

            await Task.WhenAll(
                CalendarContainer.FadeToAsync(0, 300, Easing.SinInOut),
                CalendarContainer.ScaleToAsync(0.8, 300, Easing.SinInOut));

            CalendarContainer.IsVisible = false;
            SelectedMysteryPreview.IsVisible = false;
            _resetMenuOnReturn = true;
            await Shell.Current.GoToAsync("FullMeditation");
        }
    }
}
