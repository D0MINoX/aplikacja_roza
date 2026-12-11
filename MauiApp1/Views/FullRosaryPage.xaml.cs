using MauiApp1.Models;
using MauiApp1.Services;
using Plugin.Maui.Audio;
using System.Text.Json;
using MauiGeometry = Microsoft.Maui.Controls.Shapes.Geometry;
using MauiPath = Microsoft.Maui.Controls.Shapes.Path;
using MauiPathGeometryConverter = Microsoft.Maui.Controls.Shapes.PathGeometryConverter;

namespace MauiApp1.Views
{
    /// <summary>
    /// Strona umożliwiająca indywidualne odmawianie pełnej części różańca przypadającej na bieżący dzień tygodnia (z możliwością przełączania części).
    /// Wyświetla pięć rozwijanych kart tajemnic z rozważaniami HTML (dni 5–25), odtwarzaniem audio lektora oraz trwałym zapisem postępu w lokalnym magazynie JSON.
    /// </summary>
    public partial class FullRosaryPage : ContentPage
    {
        private const double CompletedOpacity = 0.5;
        private static readonly MauiPathGeometryConverter GeometryConverter = new();

        public int date = RosaryProgressStore.MinDay;
        private bool _isBusy;
        private string _part = string.Empty;
        private RosaryPartProgress _progress = new();
        private readonly RosaryProgressStore _progressStore = new(
            Path.Combine(FileSystem.AppDataDirectory, "rosary-progress.json"));
        private readonly NotificationsService _notificationService;
        private readonly MeditationAudioService _audioService;
        private readonly IAudioManager _audioManager;
        public MeditationsService _meditationService;
        public AuthService _authService;

        private CancellationTokenSource? _audioCts;
        private IAudioPlayer? _audioPlayer;
        private Stream? _audioStream;
        private bool _isLoadingAudio;
        private bool _isAudioPaused;
        private string? _activeAudioKey;
        private Label? _activeAudioLabel;
        private Action? _collapseExpandedMystery;

        private static readonly Dictionary<string, List<MysteryItem>> _mysteriesMap = new()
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

        private static readonly string[] _partsOrder = ["Radosne", "Światła", "Bolesne", "Chwalebne"];

        private static readonly Dictionary<string, string> _partIconsMap = new()
        {
            ["Radosne"] = "radosne.png",
            ["Światła"] = "swiatla.png",
            ["Bolesne"] = "bolesne.png",
            ["Chwalebne"] = "chwalebne.png"
        };

        private static readonly Dictionary<string, string> _partDisplayNamesMap = new()
        {
            ["Radosne"] = "Część Radosna",
            ["Światła"] = "Część Światła",
            ["Bolesne"] = "Część Bolesna",
            ["Chwalebne"] = "Część Chwalebna"
        };

        private static readonly Dictionary<string, List<string>> _imagesMap = new()
        {
            ["Radosne"] = new() { "r1.png", "r2.png", "r3.png", "r4.png", "r5.png" },
            ["Światła"] = new() { "s1.png", "s2.png", "s3.png", "s4.png", "s5.png" },
            ["Bolesne"] = new() { "b1.png", "b2.png", "b3.png", "b4.png", "b5.png" },
            ["Chwalebne"] = new() { "c1.png", "c2.png", "c3.png", "c4.png", "c5.png" }
        };

        /// <summary>
        /// Inicjalizuje nową instancję strony <see cref="FullRosaryPage"/> oraz tworzy kontrolki zdefiniowane w pliku XAML.
        /// Zapisuje referencje do serwisów powiadomień, rozważań, uwierzytelniania oraz odtwarzania nagrań audio lektora.
        /// </summary>
        /// <param name="notificationsService">Serwis odpowiedzialny za obsługę powiadomień lokalnych aplikacji.</param>
        /// <param name="meditationService">Serwis pobierający treści rozważań różańcowych z API.</param>
        /// <param name="authService">Serwis uwierzytelniania przechowujący informacje o sesji użytkownika.</param>
        /// <param name="audioService">Serwis pamięci podręcznej i pobierania plików MP3 lektora dla tajemnic.</param>
        /// <param name="audioManager">Menedżer audio biblioteki <c>Plugin.Maui.Audio</c> odtwarzający nagrania MP3.</param>
        public FullRosaryPage(
            NotificationsService notificationsService,
            MeditationsService meditationService,
            AuthService authService,
            MeditationAudioService audioService,
            IAudioManager audioManager)
        {
            InitializeComponent();
            _notificationService = notificationsService;
            _meditationService = meditationService;
            _authService = authService;
            _audioService = audioService;
            _audioManager = audioManager;
            ApplyPagePartTheme(GetDefaultRosaryPartForToday());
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
                string todayPart = GetDefaultRosaryPartForToday();
                var loadedProgress = await _progressStore.LoadAsync(todayPart);
                _part = todayPart;
                _progress = loadedProgress;
                date = _progress.Day;
                ApplyPagePartTheme(_part);
                RenderMysteries();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                _part = string.Empty;
                _collapseExpandedMystery = null;
                MysteriesContainer.Children.Clear();
                await DisplayAlertAsync("Postęp różańca", "Nie udało się odczytać zapisanego postępu. Spróbuj ponownie otworzyć zakładkę.", "OK");
            }
            finally
            {
                _isBusy = false;
            }
        }

        /// <summary>
        /// Metoda cyklu życia wywoływana przy opuszczaniu zakładki pełnego różańca.
        /// Zatrzymuje ewentualne odtwarzanie lektora.
        /// </summary>
        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            StopAudio();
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
        /// Aktualizuje ikonę oraz nazwę części różańca w nagłówku (np. „Część Bolesna”) oraz przebudowuje listę pięciu tajemnic.
        /// </summary>
        private void RenderMysteries()
        {
            PartIconImage.Source = _partIconsMap.TryGetValue(_part, out string? icon) ? icon : "radosne.png";
            DateLabel.Text = _partDisplayNamesMap.TryGetValue(_part, out string? partTitle) ? partTitle : $"Część {_part}";

            MysteriesContainer.BatchBegin();
            try
            {
                _collapseExpandedMystery = null;
                MysteriesContainer.Children.Clear();
                var mysteries = _mysteriesMap[_part];
                var images = _imagesMap[_part];
                for (int i = 0; i < mysteries.Count; i++)
                {
                    AddMystery(i, mysteries[i], images[i], date, _part);
                }
            }
            finally
            {
                MysteriesContainer.BatchCommit();
            }
        }

        /// <summary>
        /// Przełącza aktualnie wyświetlaną część różańca o zadany krok (<c>-1</c> dla poprzedniej lub <c>+1</c> dla następnej),
        /// wczytuje zapisany postęp wybranej części, a następnie w jednej klatce UI aplikuje motyw kolorystyczny i odświeża listę tajemnic.
        /// </summary>
        /// <param name="offset">Kierunek zmiany części (<c>-1</c> wstecz lub <c>1</c> dalej w cyklicznej kolejności części).</param>
        /// <returns>Zadanie asynchroniczne reprezentujące zmianę części różańca.</returns>
        private async Task SwitchPartAsync(int offset)
        {
            if (_isBusy)
            {
                return;
            }

            _isBusy = true;
            try
            {
                int currentIndex = Array.IndexOf(_partsOrder, _part);
                if (currentIndex < 0)
                {
                    currentIndex = 0;
                }

                int nextIndex = (currentIndex + offset + _partsOrder.Length) % _partsOrder.Length;
                string nextPart = _partsOrder[nextIndex];
                var nextProgress = await _progressStore.LoadAsync(nextPart);

                StopAudio();
                _part = nextPart;
                _progress = nextProgress;
                date = _progress.Day;
                ApplyPagePartTheme(_part);
                RenderMysteries();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
                await DisplayAlertAsync("Różaniec", "Nie udało się przełączyć części różańca. Spróbuj ponownie.", "OK");
            }
            finally
            {
                _isBusy = false;
            }
        }

        /// <summary>
        /// Obsługuje dotknięcie lewej strzałki w nagłówku i przełącza widok na poprzednią część różańca.
        /// </summary>
        /// <param name="sender">Kontrolka przycisku poprzedniej części.</param>
        /// <param name="e">Argumenty zdarzenia dotknięcia.</param>
        private async void PreviousPartTapped(object sender, TappedEventArgs e)
        {
            await SwitchPartAsync(-1);
        }

        /// <summary>
        /// Obsługuje dotknięcie prawej strzałki w nagłówku i przełącza widok na kolejną część różańca.
        /// </summary>
        /// <param name="sender">Kontrolka przycisku następnej części.</param>
        /// <param name="e">Argumenty zdarzenia dotknięcia.</param>
        private async void NextPartTapped(object sender, TappedEventArgs e)
        {
            await SwitchPartAsync(1);
        }

        /// <summary>
        /// <summary>
        /// Buduje rozwijaną kartę pojedynczej tajemnicy zawierającą ikonę tajemnicy, jej skrócony tytuł,
        /// wyjustowany widok <see cref="WebView"/> (skonfigurowany jako przepuszczający gesty przewijania do nadrzędnego <see cref="ScrollView"/>)
        /// oraz przyciski odtwarzania lektora i oznaczenia ukończenia.
        /// </summary>
        /// <param name="index">Zero-bazowy indeks tajemnicy w obrębie danej części różańca (od 0 do 4).</param>
        /// <param name="mysteryItem">Model tajemnicy łączący skróconą etykietę wyświetlaną na nagłówku z pełną nazwą do pobrania rozważania.</param>
        /// <param name="iconSource">Nazwa zasobu graficznego ikony przypisanej do tajemnicy (np. <c>r1.png</c>).</param>
        /// <param name="day">Numer dnia rozważań (1–31), dla którego prezentowana jest karta tajemnicy.</param>
        /// <param name="part">Nazwa aktualnej części różańca wykorzystywana przy zapisie postępu.</param>
        private void AddMystery(int index, MysteryItem mysteryItem, string iconSource, int day, string part)
        {
            string mystery = mysteryItem.FullDescription;
            bool completed = _progress.IsComplete(day, index);

            var iconImage = new Image
            {
                Source = iconSource,
                WidthRequest = 58,
                HeightRequest = 58,
                Aspect = Aspect.AspectFit,
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.Center,
                InputTransparent = true
            };

            var header = new Label
            {
                Text = $"{index + 1}. {mysteryItem.ShortLabel}",
                FontSize = 19,
                FontAttributes = FontAttributes.Bold,
                VerticalOptions = LayoutOptions.Center,
                LineBreakMode = LineBreakMode.WordWrap,
                InputTransparent = true
            };
            header.SetDynamicResource(Label.TextColorProperty, "Text");

            var chevronPath = new MauiPath
            {
                Data = GeometryConverter.ConvertFromInvariantString("M 6,9 L 12,15 L 18,9") as MauiGeometry,
                StrokeThickness = 2.2,
                StrokeLineCap = Microsoft.Maui.Controls.Shapes.PenLineCap.Round,
                StrokeLineJoin = Microsoft.Maui.Controls.Shapes.PenLineJoin.Round,
                WidthRequest = 18,
                HeightRequest = 18,
                Aspect = Stretch.Uniform,
                VerticalOptions = LayoutOptions.Center,
                HorizontalOptions = LayoutOptions.End,
                InputTransparent = true
            };
            chevronPath.SetDynamicResource(MauiPath.StrokeProperty, "FadedText");

            var headerGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitionCollection
                {
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto)
                },
                ColumnSpacing = 14,
                Padding = new Thickness(12, 10),
                BackgroundColor = Colors.Transparent,
                Opacity = completed ? CompletedOpacity : 1.0
            };
            headerGrid.Add(iconImage, 0, 0);
            headerGrid.Add(header, 1, 0);
            headerGrid.Add(chevronPath, 2, 0);

            var audioLabel = new Label
            {
                Text = "🔊",
                FontSize = 20,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center,
                InputTransparent = true
            };

            var audioButton = new Border
            {
                WidthRequest = 44,
                HeightRequest = 44,
                Padding = 0,
                Margin = new Thickness(0, 6, 8, 0),
                HorizontalOptions = LayoutOptions.End,
                VerticalOptions = LayoutOptions.Start,
                ZIndex = 10,
                Content = audioLabel,
                Shadow = CreatePartShadow(5)
            };
            audioButton.SetDynamicResource(StyleProperty, "NavButton");
            var audioTap = new TapGestureRecognizer();
            audioTap.Tapped += async (_, _) => await ToggleMysteryAudioAsync(mystery, day, audioLabel);
            audioButton.GestureRecognizers.Add(audioTap);

            var loadingLabel = new Label
            {
                Text = "Ładowanie rozważania…",
                FontSize = 15,
                Margin = new Thickness(14, 12, 56, 12),
                InputTransparent = true,
                IsVisible = true
            };
            loadingLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");

            // Przezroczysta warstwa nad WebView (poniżej przycisku audio ZIndex=10),
            // dzięki której kółko myszy na Windowsie oraz gesty dotyku trafiają do głównego ScrollView.
            // Używamy Grid zamiast BoxView, ponieważ globalny styl BoxView w DefaultStyles.xaml
            // wymusza HeightRequest=1 i BackgroundColor=Accent (tworząc poziomą linię w poprzek tekstu).
            var scrollTouchShield = new Grid
            {
                BackgroundColor = Colors.Transparent,
                HorizontalOptions = LayoutOptions.Fill,
                VerticalOptions = LayoutOptions.Fill,
                ZIndex = 5
            };

            WebView? webView = null;
            var webViewContainer = new Grid
            {
                MinimumHeightRequest = 56
            };
            webViewContainer.Children.Add(loadingLabel);
            webViewContainer.Children.Add(scrollTouchShield);
            webViewContainer.Children.Add(audioButton);

            var completeLabel = new Label
            {
                Text = completed ? "Ukończono" : "Ukończono",
                InputTransparent = true
            };
            completeLabel.SetDynamicResource(StyleProperty, "OptionLabel");

            var complete = new Border
            {
                IsEnabled = false,
                MinimumHeightRequest = 48,
                Margin = new Thickness(12, 8, 12, 12),
                Opacity = 0.5,
                Content = completeLabel,
                Shadow = CreatePartShadow(5)
            };
            complete.SetDynamicResource(StyleProperty, "NavButton");

            var completeTap = new TapGestureRecognizer();
            complete.GestureRecognizers.Add(completeTap);

            var content = new VerticalStackLayout
            {
                Spacing = 4,
                IsVisible = false
            };
            content.Children.Add(webViewContainer);
            content.Children.Add(complete);

            var cardStack = new VerticalStackLayout
            {
                Spacing = 0
            };
            cardStack.Children.Add(headerGrid);
            cardStack.Children.Add(content);

            var border = new Border
            {
                Content = cardStack,
                Margin = 0,
                Padding = 0,
                MinimumHeightRequest = 68,
                Shadow = CreatePartShadow(20)
            };
            border.SetDynamicResource(StyleProperty, "MenuOption");
            MysteriesContainer.Children.Add(border);

            bool isExpanded = false;
            bool loading = false;
            bool loaded = false;

            Action? collapseSelf = null;
            collapseSelf = () =>
            {
                if (!isExpanded)
                {
                    return;
                }

                isExpanded = false;
                content.IsVisible = false;
                _ = chevronPath.RotateToAsync(0, 160, Easing.CubicInOut);
                if (ReferenceEquals(_collapseExpandedMystery, collapseSelf))
                {
                    _collapseExpandedMystery = null;
                }
            };

            var headerTap = new TapGestureRecognizer();
            headerTap.Tapped += async (_, _) =>
            {
                if (isExpanded)
                {
                    collapseSelf();
                    return;
                }

                if (_collapseExpandedMystery != null && !ReferenceEquals(_collapseExpandedMystery, collapseSelf))
                {
                    _collapseExpandedMystery();
                }

                isExpanded = true;
                content.IsVisible = true;
                _collapseExpandedMystery = collapseSelf;
                _ = chevronPath.RotateToAsync(180, 160, Easing.CubicInOut);

                if (loading || loaded)
                {
                    return;
                }

                if (webView == null)
                {
                    webView = CreateScrollPassthroughWebView(() => loadingLabel.IsVisible = false);
                    webViewContainer.Children.Insert(0, webView);
                }

                loading = true;
                loadingLabel.IsVisible = true;
                try
                {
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
                    complete.Opacity = complete.IsEnabled ? 1.0 : 0.5;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                    LoadHtmlToWebView(
                        webView,
                        "<p>Nie udało się pobrać rozważania. Zwiń i ponownie rozwiń tajemnicę, aby spróbować jeszcze raz.</p>");
                }
                finally
                {
                    loading = false;
                }
            };
            headerGrid.GestureRecognizers.Add(headerTap);

            completeTap.Tapped += async (_, _) =>
            {
                if (_isBusy || completed || !complete.IsEnabled)
                {
                    return;
                }

                _isBusy = true;
                complete.IsEnabled = false;
                complete.Opacity = 0.5;
                try
                {
                    _progress = await _progressStore.CompleteAsync(part, day, index);
                    completed = true;
                    completeLabel.Text = "Ukończono ✓";
                    headerGrid.Opacity = CompletedOpacity;
                    collapseSelf();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(ex);
                    complete.IsEnabled = true;
                    complete.Opacity = 1.0;
                    await DisplayAlertAsync("Zapis postępu", "Nie udało się zapisać ukończenia. Spróbuj ponownie.", "OK");
                }
                finally
                {
                    _isBusy = false;
                }
            };
        }

        /// <summary>
        /// Aplikuje kolory wybranej części różańca lokalnie do zasobów strony, przycisków nawigacyjnych nagłówka oraz dolnego menu,
        /// bez modyfikowania globalnych zasobów aplikacji.
        /// </summary>
        private void ApplyPagePartTheme(string part)
        {
            ThemeManager.ApplyTheme(Resources, part);

            PreviousPartButton.Shadow = CreatePartShadow(5);
            NextPartButton.Shadow = CreatePartShadow(5);

            if (Resources.TryGetValue("Secondary", out object? secondaryObj) && secondaryObj is Color secondaryColor &&
                Resources.TryGetValue("Tertiary", out object? tertiaryObj) && tertiaryObj is Color tertiaryColor)
            {
                RosaryBottomMenu.ApplyLocalThemeColors(secondaryColor, tertiaryColor);
            }
        }

        /// <summary>
        /// Tworzy obiekt <see cref="Shadow"/> wykorzystujący lokalny kolor <c>Secondary</c> z zasobów bieżącej strony <see cref="FullRosaryPage"/>.
        /// </summary>
        private Shadow CreatePartShadow(float radius)
        {
            var shadow = new Shadow
            {
                Offset = new Point(0, 0),
                Radius = radius,
                Opacity = 0.8f
            };

            if (Resources.TryGetValue("Secondary", out object? secondaryObj) && secondaryObj is Color secondaryColor)
            {
                shadow.Brush = new SolidColorBrush(secondaryColor);
            }
            else
            {
                shadow.SetDynamicResource(Shadow.BrushProperty, "Secondary");
            }

            return shadow;
        }

        /// <summary>
        /// Tworzy instancję <see cref="WebView"/> wyświetlającą wyjustowany tekst HTML z dzieleniem wyrazów,
        /// automatycznie rozciąganą na pełną wysokość całego rozważania i przepuszczającą gesty przewijania do <see cref="ScrollView"/>.
        /// </summary>
        private static WebView CreateScrollPassthroughWebView(Action? onContentMeasured = null)
        {
            var wv = new WebView
            {
                InputTransparent = true,
                MinimumHeightRequest = 56,
                ZIndex = 0
            };
            wv.Navigating += OnMeditationWebViewNavigating;
            wv.HandlerChanged += (_, _) =>
            {
#if ANDROID
                if (wv.Handler?.PlatformView is Android.Webkit.WebView androidWebView)
                {
                    androidWebView.Focusable = false;
                    androidWebView.FocusableInTouchMode = false;
                    androidWebView.Clickable = false;
                    androidWebView.LongClickable = false;
                    androidWebView.VerticalScrollBarEnabled = false;
                    androidWebView.HorizontalScrollBarEnabled = false;
                    androidWebView.Touch += (s, e) =>
                    {
                        (s as Android.Views.View)?.Parent?.RequestDisallowInterceptTouchEvent(false);
                        e.Handled = true;
                    };
                }
#elif IOS || MACCATALYST
                if (wv.Handler?.PlatformView is WebKit.WKWebView wkWebView)
                {
                    wkWebView.UserInteractionEnabled = false;
                    wkWebView.ScrollView.ScrollEnabled = false;
                    wkWebView.ScrollView.Bounces = false;
                }
#elif WINDOWS
                if (wv.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.WebView2 winWebView)
                {
                    winWebView.IsHitTestVisible = false;
                }
#endif
            };

            double lastMeasuredWidth = -1;
            wv.Navigated += async (_, _) =>
            {
                try
                {
                    if (onContentMeasured != null)
                    {
                        MainThread.BeginInvokeOnMainThread(onContentMeasured);
                    }

                    lastMeasuredWidth = wv.Width;
                    await UpdateWebViewHeightAsync(wv);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"WebView.Navigated error: {ex.Message}");
                }
            };

            wv.SizeChanged += async (_, _) =>
            {
                try
                {
                    if (wv.Width > 0 && Math.Abs(wv.Width - lastMeasuredWidth) > 2)
                    {
                        lastMeasuredWidth = wv.Width;
                        await UpdateWebViewHeightAsync(wv);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"WebView.SizeChanged error: {ex.Message}");
                }
            };

            return wv;
        }

        /// <summary>
        /// Odczytuje rzeczywistą wysokość kontenera <c>#meditation-root</c> w pikselach CSS (odpowiadających jednostkom niezależnym MAUI)
        /// i ustawia <see cref="VisualElement.HeightRequest"/> tak, aby całe rozważanie było widoczne bez wewnętrznego paska przewijania.
        /// </summary>
        private static async Task UpdateWebViewHeightAsync(WebView wv)
        {
            const string measureJs = "(function(){ var el = document.getElementById('meditation-root'); return el ? Math.ceil(el.getBoundingClientRect().height).toString() : '0'; })()";

            for (int pass = 0; pass < 3; pass++)
            {
                if (pass > 0)
                {
                    await Task.Delay(pass == 1 ? 70 : 200);
                }

                try
                {
                    string? raw = await wv.EvaluateJavaScriptAsync(measureJs);
                    string cleaned = raw?.Trim('"', '\'', ' ') ?? "0";
                    if (double.TryParse(cleaned, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out double h)
                        && h > 20)
                    {
                        double targetHeight = h + 20;
                        if (Math.Abs(wv.HeightRequest - targetHeight) > 1)
                        {
                            wv.HeightRequest = targetHeight;
                        }
                    }
                }
                catch
                {
                }
            }
        }

        /// <summary>
        /// Blokuje nawigację na zewnętrzne adresy HTTP/HTTPS wewnątrz kontrolki <see cref="WebView"/> z treścią rozważania.
        /// </summary>
        /// <param name="sender">Kontrolka <see cref="WebView"/> inicjująca nawigację.</param>
        /// <param name="e">Argumenty zdarzenia z docelowym adresem URL oraz flagą anulowania.</param>
        private static void OnMeditationWebViewNavigating(object? sender, WebNavigatingEventArgs e)
        {
            if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri)
                && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && uri.Host != "0.0.0.1"
                && uri.Host != "0.0.0.0"
                && uri.Host != "localhost")
            {
                e.Cancel = true;
            }
        }

        /// <summary>
        /// Opakowuje treść rozważania w pełny szablon HTML5 z regułami bezpieczeństwa CSP, justowaniem i dzieleniem wyrazów
        /// oraz kontenerem pomiarowym <c>#meditation-root</c>.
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
    <meta http-equiv='Content-Security-Policy' content=""object-src 'none'; frame-src 'none'; connect-src 'none'; base-uri 'none'; form-action 'none'; style-src 'unsafe-inline'; img-src data:;"">
    <meta name='viewport' content='width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no'>      
    <style>          
        html, body {{              
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif;              
            font-size: 16px;              
            line-height: 1.6;              
            color: {textColor};              
            padding: 0;              
            margin: 0;              
            background-color: {bgColor};                              
            text-align: justify;              
            text-justify: inter-word;                              
            -webkit-hyphens: auto;              
            -moz-hyphens: auto;              
            -ms-hyphens: auto;              
            hyphens: auto;
            overflow: hidden;
            user-select: none;
            -webkit-user-select: none;
        }}
        #meditation-root {{
            padding: 8px 12px 12px 12px;
            overflow: hidden;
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
        #meditation-root > h1:first-child, #meditation-root > h2:first-child, #meditation-root > p:first-child {{
            margin-top: 4px;
            padding-right: 48px;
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
    <div id='meditation-root'>{contentHtml}</div>  
</body>  
</html>";

            try
            {
                meditationWebView.Source = new HtmlWebViewSource
                {
                    Html = fullHtmlPage
                };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"FullRosaryPage.LoadHtmlToWebView error: {ex.Message}");
            }
        }

        /// <summary>
        /// Obsługuje dotknięcie przycisku przejścia do poprzedniego dnia rozważań pełnego różańca.
        /// Zatrzymuje aktywne audio, zmniejsza numer dnia w zakresie 5–25 (z zawinięciem do 25) i ponownie generuje karty pięciu tajemnic.
        /// </summary>
        /// <param name="sender">Kontrolka przycisku nawigacji wstecz wywołująca zdarzenie.</param>
        /// <param name="e">Argumenty zdarzenia kliknięcia lub dotknięcia.</param>
        private void PreviousTapped(object sender, EventArgs e)
        {
            if (_isBusy || string.IsNullOrEmpty(_part))
            {
                return;
            }

            StopAudio();
            if (--date < RosaryProgressStore.MinDay)
            {
                date = RosaryProgressStore.MaxDay;
            }

            RenderMysteries();
        }

        /// <summary>
        /// Obsługuje dotknięcie przycisku przejścia do następnego dnia rozważań pełnego różańca.
        /// Zatrzymuje aktywne audio, zwiększa numer dnia w zakresie 5–25 (z zawinięciem do 5) i odświeża listę rozwijanych kart tajemnic.
        /// </summary>
        /// <param name="sender">Kontrolka przycisku nawigacji w przód wywołująca zdarzenie.</param>
        /// <param name="e">Argumenty zdarzenia kliknięcia lub dotknięcia.</param>
        private void NextTapped(object sender, EventArgs e)
        {
            if (_isBusy || string.IsNullOrEmpty(_part))
            {
                return;
            }

            StopAudio();
            if (++date > RosaryProgressStore.MaxDay)
            {
                date = RosaryProgressStore.MinDay;
            }

            RenderMysteries();
        }

        /// <summary>
        /// Uruchamia, pauzuje, wznawia lub przełącza odtwarzanie nagrania lektorskiego MP3 dla wybranej tajemnicy oraz dnia cyklu (5–25).
        /// W przypadku wyboru innej tajemnicy automatycznie zatrzymuje poprzednie nagranie i przywraca jego ikonę.
        /// </summary>
        /// <param name="mystery">Pełna nazwa tajemnicy różańcowej używana do pobrania lub odczytu pliku MP3 z cache.</param>
        /// <param name="day">Numer dnia cyklu (5–25), dla którego odtwarzane jest rozważanie.</param>
        /// <param name="buttonLabel">Etykieta przycisku audio danej karty aktualizowana symbolami stanu (<c>🔊</c>, <c>⏳</c>, <c>⏸</c>, <c>▶</c>).</param>
        /// <returns>Zadanie asynchroniczne reprezentujące operację obsługi odtwarzania.</returns>
        private async Task ToggleMysteryAudioAsync(string mystery, int day, Label buttonLabel)
        {
            string key = $"{mystery}|{day}";

            if (_activeAudioKey == key)
            {
                if (_isLoadingAudio)
                {
                    StopAudio();
                    return;
                }

                if (_audioPlayer != null)
                {
                    if (_audioPlayer.IsPlaying)
                    {
                        _audioPlayer.Pause();
                        _isAudioPaused = true;
                        buttonLabel.Text = "▶";
                        return;
                    }

                    if (_isAudioPaused)
                    {
                        _audioPlayer.Play();
                        _isAudioPaused = false;
                        buttonLabel.Text = "⏸";
                        return;
                    }
                }
            }

            StopAudio();

            _activeAudioKey = key;
            _activeAudioLabel = buttonLabel;
            _audioCts = new CancellationTokenSource();
            var token = _audioCts.Token;
            _isLoadingAudio = true;
            buttonLabel.Text = "⏳";

            try
            {
                string? audioPath = await _audioService.GetOrDownloadAudioPathAsync(mystery, day, token);
                token.ThrowIfCancellationRequested();

                if (string.IsNullOrEmpty(audioPath))
                {
                    StopAudio();
                    await DisplayAlertAsync("Brak nagrania", "Nie udało się pobrać nagrania lektora dla tej tajemnicy. Sprawdź połączenie z internetem.", "OK");
                    return;
                }

                _audioStream = File.OpenRead(audioPath);
                _audioPlayer = _audioManager.CreatePlayer(_audioStream);
                _audioPlayer.PlaybackEnded += OnAudioPlaybackEnded;
                _audioPlayer.Play();
                _isAudioPaused = false;
                buttonLabel.Text = "⏸";
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"FullRosary audio error: {ex.Message}");
                StopAudio();
                await DisplayAlertAsync("Błąd audio", "Nie udało się odtworzyć nagrania lektora.", "OK");
            }
            finally
            {
                _isLoadingAudio = false;
            }
        }

        /// <summary>
        /// Obsługuje naturalne zakończenie odtwarzania nagrania MP3, zwalniając zasoby odtwarzacza i przywracając ikonę głośnika na aktywnej karcie.
        /// </summary>
        /// <param name="sender">Instancja odtwarzacza audio zgłaszająca zakończenie odtwarzania.</param>
        /// <param name="e">Argumenty zdarzenia zakończenia odtwarzania.</param>
        private void OnAudioPlaybackEnded(object? sender, EventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(StopAudio);
        }

        /// <summary>
        /// Zatrzymuje pobieranie i odtwarzanie audio lektora, zwalnia zasoby odtwarzacza oraz przywraca domyślną ikonę <c>🔊</c> na aktywnym przycisku.
        /// </summary>
        private void StopAudio()
        {
            if (_audioCts is { IsCancellationRequested: false })
            {
                _audioCts.Cancel();
            }

            _audioCts?.Dispose();
            _audioCts = null;
            _isLoadingAudio = false;

            if (_audioPlayer != null)
            {
                _audioPlayer.PlaybackEnded -= OnAudioPlaybackEnded;
                try
                {
                    if (_audioPlayer.IsPlaying)
                    {
                        _audioPlayer.Stop();
                    }
                }
                catch
                {
                }

                _audioPlayer.Dispose();
                _audioPlayer = null;
            }

            _audioStream?.Dispose();
            _audioStream = null;
            _isAudioPaused = false;

            if (_activeAudioLabel != null)
            {
                _activeAudioLabel.Text = "🔊";
                _activeAudioLabel = null;
            }

            _activeAudioKey = null;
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
