using CommunityToolkit.Maui.Extensions;
using MauiApp1.Components;
using MauiApp1.Models;
using MauiApp1.Services;
using Plugin.Maui.Audio;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MauiApp1;

/// <summary>
/// Strona pełnoekranowego widoku pojedynczego rozważania różańcowego renderowanego w kontrolce <see cref="WebView"/>.
/// Obsługuje przełączanie dni cyklu (0–31), oznaczanie ukończenia modlitwy, pamięć podręczną offline dla tekstów i nagrań oraz odtwarzanie lektora MP3 z automatycznym przełączeniem awaryjnym na systemowy syntezator mowy (TTS).
/// </summary>
public partial class FullMeditationPage : ContentPage, IQueryAttributable
{
    private static readonly Lazy<Task<Dictionary<string, Dictionary<int, string>>>> SectionTitles =
        new(LoadSectionTitlesAsync);
    private int _dateUpdateVersion;

    public int date;
    private string _currentMystery = "Zwiastowanie Najświętszej Maryi Pannie";
    private string _meditationText;
    private bool _isBusy = false;
    private readonly NotificationsService _notificationService;
    public MeditationsService _meditationService;
    public AuthService _authService;
    private readonly ParishService _parishService;
    private readonly MeditationAudioService _audioService;
    private readonly IAudioManager _audioManager;

    private enum AudioMode { None, Meditation, RosaryDecade }

    private string _plainText = "";
    private CancellationTokenSource? _ttsCts;
    private bool _isSpeaking;
    private bool _isLoadingAudio;
    private bool _isAudioPaused;
    private AudioMode _activeAudioMode = AudioMode.None;
    private IAudioPlayer? _audioPlayer;
    private Stream? _audioStream;
    private int _userParishId;
    private string _userParishName = string.Empty;
    private bool _isOpeningIntentions;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="FullMeditationPage"/> oraz ładuje definicję kontrolek z pliku XAML.
    /// Przypisuje wstrzyknięte serwisy powiadomień, rozważań, uwierzytelniania oraz odtwarzania i pobierania nagrań audio.
    /// </summary>
    /// <param name="notificationsService">Serwis zarządzający powiadomieniami i przypomnieniami lokalnymi.</param>
    /// <param name="meditationService">Serwis pobierający treści rozważań różańcowych z serwera API.</param>
    /// <param name="authService">Serwis uwierzytelniania przechowujący kontekst sesji użytkownika.</param>
    /// <param name="audioService">Serwis odpowiedzialny za pobieranie i lokalne buforowanie plików audio MP3 rozważań.</param>
    /// <param name="audioManager">Menedżer biblioteki audio służący do tworzenia natywnego odtwarzacza strumieni MP3.</param>
    public FullMeditationPage(
        NotificationsService notificationsService,
        MeditationsService meditationService,
        AuthService authService,
        ParishService parishService,
        MeditationAudioService audioService,
        IAudioManager audioManager)
    {
        InitializeComponent();
        _notificationService = notificationsService;
        _meditationService = meditationService;
        _authService = authService;
        _parishService = parishService;
        _audioService = audioService;
        _audioManager = audioManager;
    }

    /// <summary>
    /// Odbiera atrybuty zapytania przekazane podczas nawigacji Shell do bieżącej strony.
    /// Jeżeli przekazano klucz <c>MeditationContent</c>, konwertuje otrzymany HTML na czysty tekst dla lektora TTS i wyświetla treść w kontrolce <c>MeditationWebView</c>.
    /// </summary>
    /// <param name="query">Słownik parametrów nawigacyjnych przekazanych do strony przez mechanizm Shell.</param>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.ContainsKey("MeditationContent"))
        {
            _meditationText = query["MeditationContent"] as string;
            _plainText = HtmlToPlainText(_meditationText);

            if (MeditationWebView != null)
            {
                LoadHtmlToWebView(_meditationText);
            }
        }
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy pojawieniu się strony pełnego rozważania na ekranie.
    /// Odczytuje z preferencji ostatnio wybrany dzień oraz tajemnicę różańcową i uruchamia załadowanie właściwej treści rozważania.
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        _isBusy = true;

        date = Preferences.Default.Get("LastDate", 0);
        string savedGroup = Preferences.Default.Get("LastGroup", "Radosne");
        string savedMystery = Preferences.Default.Get("LastMystery", "Zwiastowanie Najświętszej Maryi Pannie");
        _isBusy = false;
        // UpdateUI();
        UpdateDate();
        _ = RefreshUserParishAsync();
    }

    /// <summary>
    /// Sprawdza, czy zalogowany użytkownik należy do jakiejkolwiek parafii (do wyświetlenia sekcji intencji parafialnych w popupie).
    /// Korzysta najpierw z lokalnie zapamiętanego stanu, a następnie odświeża go z serwera API.
    /// </summary>
    private async Task RefreshUserParishAsync()
    {
        int userId = await TryGetLoggedInUserIdAsync();
        if (userId <= 0)
        {
            _userParishId = 0;
            _userParishName = string.Empty;
            return;
        }

        string cacheKey = $"UserHasParish_{userId}";
        string cachedIdKey = $"UserParishId_{userId}";
        string cachedNameKey = $"UserParishName_{userId}";

        bool cachedHasParish = Preferences.Default.Get(cacheKey, false);
        _userParishId = cachedHasParish ? Preferences.Default.Get(cachedIdKey, 0) : 0;
        _userParishName = cachedHasParish ? Preferences.Default.Get(cachedNameKey, string.Empty) : string.Empty;

        try
        {
            var (isSuccess, parish, _) = await _parishService.GetUserParish(userId);
            if (!isSuccess || parish == null)
            {
                return;
            }

            bool hasParish = parish.Id > 0;
            _userParishId = hasParish ? parish.Id : 0;
            _userParishName = hasParish ? (parish.Name ?? string.Empty) : string.Empty;

            Preferences.Default.Set(cacheKey, hasParish);
            Preferences.Default.Set(cachedIdKey, _userParishId);
            Preferences.Default.Set(cachedNameKey, _userParishName);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"RefreshUserParishAsync error: {ex.Message}");
        }
    }

    private async Task<int> TryGetLoggedInUserIdAsync()
    {
        string? token = _authService.Token;
        if (string.IsNullOrEmpty(token))
        {
            if (!await _authService.CheckAndSetTokenAsync())
            {
                return -1;
            }

            token = _authService.Token;
        }

        if (string.IsNullOrEmpty(token))
        {
            return -1;
        }

        try
        {
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
            string? userIdClaim = jwt.Claims.FirstOrDefault(c =>
                c.Type == ClaimTypes.NameIdentifier ||
                c.Type == "nameid" ||
                c.Type == "sub")?.Value;

            return int.TryParse(userIdClaim, out int userId) ? userId : -1;
        }
        catch
        {
            return -1;
        }
    }

    private async void RosaryAudioTapped(object sender, TappedEventArgs e)
    {
        // Jeśli gra lub ładuje się lektor rozważania -> najpierw zatrzymaj
        if (_activeAudioMode == AudioMode.Meditation)
        {
            StopSpeaking();
        }

        // Jeśli trwa ładowanie nagrania różańca -> anuluj
        if (_activeAudioMode == AudioMode.RosaryDecade && _isLoadingAudio)
        {
            StopSpeaking();
            return;
        }

        // Jeśli gra nagranie różańca -> pauza / wznowienie w tym samym miejscu
        if (_activeAudioMode == AudioMode.RosaryDecade && _audioPlayer != null)
        {
            if (_audioPlayer.IsPlaying)
            {
                _audioPlayer.Pause();
                _isAudioPaused = true;
                SetRosaryAudioButtonStatus("▶");
                return;
            }

            if (_isAudioPaused)
            {
                _audioPlayer.Play();
                _isAudioPaused = false;
                SetRosaryAudioButtonStatus("⏸");
                return;
            }
        }

        _ttsCts = new CancellationTokenSource();
        var token = _ttsCts.Token;
        _activeAudioMode = AudioMode.RosaryDecade;
        _isLoadingAudio = true;
        SetRosaryAudioButtonStatus("⏳");

        try
        {
            string? audioPath = await _audioService.GetOrDownloadRosaryDecadeAudioPathAsync(token);
            token.ThrowIfCancellationRequested();

            if (!string.IsNullOrEmpty(audioPath) && TryStartAudioPlayer(audioPath, AudioMode.RosaryDecade))
            {
                _isLoadingAudio = false;
                return;
            }

            StopSpeaking();
            await DisplayAlertAsync("Brak nagrania", "Nagranie dziesiątki różańca nie jest jeszcze dostępne na serwerze.", "OK");
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Rosary audio error: {ex.Message}");
            StopSpeaking();
            await DisplayAlertAsync("Błąd", "Nie udało się odtworzyć modlitwy różańcowej.", "OK");
        }
        finally
        {
            _isLoadingAudio = false;
            if (_audioPlayer == null && _activeAudioMode == AudioMode.RosaryDecade)
            {
                _activeAudioMode = AudioMode.None;
                SetRosaryAudioButtonStatus(null);
            }
        }
    }

    private void SetRosaryAudioButtonStatus(string? symbol)
    {
        bool showSymbol = !string.IsNullOrEmpty(symbol);
        RosaryAudioIcon.IsVisible = !showSymbol;
        RosaryAudioStatusLabel.IsVisible = showSymbol;
        if (showSymbol)
        {
            RosaryAudioStatusLabel.Text = symbol;
        }
    }

    private async void IntentionsTapped(object sender, TappedEventArgs e)
    {
        if (_isOpeningIntentions)
        {
            return;
        }

        _isOpeningIntentions = true;
        try
        {
            int resolvedMonth = DateTime.Now.Month;
            string papalHtml = Preferences.Default.Get($"PapalIntentionsHtml_m{resolvedMonth}", string.Empty);
            bool hasParish = _userParishId > 0;
            string parishName = _userParishName;
            string parishHtml = hasParish
                ? Preferences.Default.Get($"ParishIntentions_{_userParishId}_m{resolvedMonth}", string.Empty)
                : string.Empty;

            var papalTask = _parishService.GetPapalIntentionsAsync();
            Task<(bool isSuccess, ParishService.ParishIntentionsDto? Data, string? ErrorMessage)>? parishTask =
                hasParish ? _parishService.GetParishIntentionsAsync(_userParishId) : null;

            var papalResult = await papalTask;
            if (papalResult.isSuccess)
            {
                if (papalResult.Month is >= 1 and <= 12)
                {
                    resolvedMonth = papalResult.Month;
                }
                papalHtml = papalResult.Content ?? string.Empty;
                Preferences.Default.Set($"PapalIntentionsHtml_m{resolvedMonth}", papalHtml);
            }

            if (parishTask != null)
            {
                var parishResult = await parishTask;
                if (parishResult.isSuccess && parishResult.Data != null)
                {
                    if (parishResult.Data.Month is >= 1 and <= 12)
                    {
                        resolvedMonth = parishResult.Data.Month;
                    }
                    parishName = string.IsNullOrWhiteSpace(parishResult.Data.ParishName) ? parishName : parishResult.Data.ParishName;
                    parishHtml = parishResult.Data.Content ?? string.Empty;
                    Preferences.Default.Set($"ParishIntentions_{_userParishId}_m{resolvedMonth}", parishHtml);
                }
            }

            await this.ShowPopupAsync(new ParishIntentionsPopup(papalHtml, hasParish, parishName, parishHtml, resolvedMonth));
        }
        finally
        {
            _isOpeningIntentions = false;
        }
    }

    /// <summary>
    /// Odświeża widok rozważania dla aktualnie ustawionego dnia (<see cref="date"/>) oraz zapisanej tajemnicy różańcowej.
    /// Zatrzymuje ewentualne odtwarzanie audio, pobiera nagłówek sekcji tematycznej, wczytuje treść rozważania z pliku offline lub z serwera API oraz opcjonalnie uruchamia w tle pobieranie nagrań MP3.
    /// </summary>
    private async void UpdateDate()
    {
        if (_isBusy)
        {
            return;
        }

        int updateVersion = ++_dateUpdateVersion;
        int selectedDay = date;

        try
        {
            StopSpeaking();
            SectionTitleLabel.IsVisible = false;

            string selectedMystery = Preferences.Default.Get("LastMystery", "Zwiastowanie Najświętszej Maryi Pannie");
            _currentMystery = selectedMystery;
            MysteryLabel.Text = selectedMystery;
            UpdateCompleteButtonState(selectedMystery, selectedDay);
            if (string.IsNullOrEmpty(selectedMystery))
            {
                return;
            }

            LoadHtmlToWebView("<p style='text-align: center; font-style: italic;'>Ładowanie ....</p>");

            string? sectionTitle = await GetSectionTitleAsync(selectedMystery, selectedDay);
            if (updateVersion != _dateUpdateVersion)
            {
                return;
            }

            SectionTitleLabel.Text = sectionTitle;
            SectionTitleLabel.IsVisible = !string.IsNullOrWhiteSpace(sectionTitle);

            var data = await GetMeditationFromLocalFile(selectedDay, selectedMystery);
            if (data == null &&
                Preferences.Default.Get("AutoDownloadMeditations", false) &&
                await DownloadAllMeditationsForMystery(selectedMystery))
            {
                data = await GetMeditationFromLocalFile(selectedDay, selectedMystery);
            }

            if (Preferences.Default.Get(MeditationAudioService.AutoDownloadAudioPreferenceKey, false))
            {
                _audioService.EnsureMysteryAudioDownloadedInBackground(selectedMystery, selectedDay);
            }

            data ??= await _meditationService.GetMeditationData(selectedDay, selectedMystery);
            if (updateVersion == _dateUpdateVersion)
            {
                ApplyMeditationData(data);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            CrashReportService.SaveCrash("FullMeditationPage.UpdateDate", ex);
            if (updateVersion == _dateUpdateVersion)
            {
                LoadHtmlToWebView("<p style='text-align: center; color: red;'>Błąd połączenia</p>");
            }
        }
    }

    /// <summary>
    /// Wyznacza tytuł kilkudniowej sekcji tematycznej przypadającej na wskazany dzień rozważań danej tajemnicy.
    /// Mapuje numer dnia na początek przedziału tematycznego (1, 5, 12, 19 lub 26) i wyszukuje odpowiadający mu nagłówek w słowniku zasobów.
    /// </summary>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej, dla której wyszukiwany jest tytuł sekcji.</param>
    /// <param name="day">Numer dnia w cyklu rozważań (od 0 do 31).</param>
    /// <returns>Tytuł sekcji tematycznej lub <see langword="null"/>, gdy dzień nie należy do żadnej sekcji (np. wprowadzenie lub dodatek) albo brak wpisu.</returns>
    private static async Task<string?> GetSectionTitleAsync(string mystery, int day)
    {
        int sectionStart = day switch
        {
            >= 1 and <= 4 => 1,
            >= 5 and <= 11 => 5,
            >= 12 and <= 18 => 12,
            >= 19 and <= 25 => 19,
            >= 26 and <= 30 => 26,
            _ => 0
        };
        if (sectionStart == 0)
        {
            return null;
        }

        var titles = await SectionTitles.Value;
        return titles.TryGetValue(mystery, out var sections) &&
               sections.TryGetValue(sectionStart, out var title)
            ? title
            : null;
    }

    /// <summary>
    /// Wczytuje i deserializuje plik pakietu aplikacji <c>meditation-section-titles.json</c> zawierający tytuły sekcji tematycznych dla poszczególnych tajemnic.
    /// W razie braku pliku lub błędu formatu JSON zwraca pusty słownik niewrażliwy na wielkość liter, aby nie przerywać działania widoku.
    /// </summary>
    /// <returns>Słownik mapujący nazwę tajemnicy różańcowej na słownik początkowych dni sekcji i ich tytułów.</returns>
    private static async Task<Dictionary<string, Dictionary<int, string>>> LoadSectionTitlesAsync()
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync("meditation-section-titles.json");
            var titles = await JsonSerializer.DeserializeAsync<Dictionary<string, Dictionary<int, string>>>(stream);
            if (titles != null)
            {
                return new(titles, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }

        return new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Przetwarza pobrany model rozważania i przekazuje go do wyświetlenia na ekranie.
    /// Zapisuje czysty tekst pozbawiony znaczników HTML na potrzeby syntezatora mowy TTS oraz renderuje pełny kod HTML w kontrolce <c>MeditationWebView</c>.
    /// </summary>
    /// <param name="data">Obiekt rozważania zawierający sformatowaną treść HTML lub <see langword="null"/> w przypadku braku danych.</param>
    private void ApplyMeditationData(LocalMeditation data)
    {
        string rawContent = data?.Content ?? "Brak rozważania";
        _plainText = HtmlToPlainText(rawContent);
        LoadHtmlToWebView(rawContent);
    }

    /// <summary>
    /// Opakowuje przekazaną treść rozważania w kompletny dokument HTML5 z polityką bezpieczeństwa CSP oraz arkuszem stylów CSS.
    /// Dopasowuje kolory tła i tekstu do aktywnego trybu jasnego lub ciemnego aplikacji, obsługuje klasy edytora Quill i ładuje dokument do <c>MeditationWebView</c>.
    /// </summary>
    /// <param name="contentHtml">Fragment kodu HTML stanowiący właściwą treść rozważania lub komunikatu pomocniczego.</param>
    private void LoadHtmlToWebView(string contentHtml)
    {
        if (MeditationWebView == null)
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
    <meta http-equiv='Content-Security-Policy' content=""default-src 'none'; script-src 'none'; object-src 'none'; frame-src 'none'; connect-src 'none'; base-uri 'none'; form-action 'none'; style-src 'unsafe-inline'; img-src data:;"">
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

        try
        {
            MeditationWebView.Source = new HtmlWebViewSource
            {
                Html = fullHtmlPage
            };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"LoadHtmlToWebView error: {ex.Message}");
        }
    }

    /// <summary>
    /// Blokuje otwieranie zewnętrznych adresów HTTP/HTTPS wewnątrz kontrolki <see cref="WebView"/> wyświetlającej rozważanie,
    /// ograniczając nawigację wyłącznie do lokalnie wygenerowanej treści HTML.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="WebView"/> inicjująca nawigację.</param>
    /// <param name="e">Argumenty zdarzenia zawierające docelowy adres URL i flagę anulowania.</param>
    private void OnMeditationWebViewNavigating(object? sender, WebNavigatingEventArgs e)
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
    /// Aktualizuje wygląd przycisku <c>Ukończono</c> na podstawie zapisanego postępu w <see cref="RosaryCycle"/> —
    /// przyciemnia go i wyświetla znacznik <c>✓</c>, jeśli bieżący dzień tajemnicy został już wcześniej odmówiony.
    /// </summary>
    private void UpdateCompleteButtonState(string mystery, int day)
    {
        RosaryCycle.ExpireIfDue(DateTime.Today);
        bool isCompleted = !string.IsNullOrWhiteSpace(mystery) && day <= RosaryCycle.CompletedDay(mystery);
        Complete.Opacity = isCompleted ? 0.5 : 1.0;
        CompleteLabel.Text = isCompleted ? "Ukończono" : "Ukończono";
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku oznaczającego bieżące rozważanie jako odmówione lub cofającego jego ukończenie.
    /// Przy ponownym kliknięciu już ukończonego dnia przywraca poprzednio zapisany postęp w <see cref="RosaryCycle"/>,
    /// a przy nowym ukończeniu zapisuje bieżący dzień i tajemnicę z dzisiejszą datą.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku ukończenia rozważania, która wywołała zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private void CompletedTapped(object sender, TappedEventArgs e)
    {
        string mystery = Preferences.Default.Get("LastMystery", string.Empty);
        if (string.IsNullOrWhiteSpace(mystery))
        {
            return;
        }

        RosaryCycle.ExpireIfDue(DateTime.Today);
        if (date <= RosaryCycle.CompletedDay(mystery))
        {
            RosaryCycle.Uncomplete(mystery, date, DateTime.Today);
            UpdateCompleteButtonState(mystery, date);
            return;
        }

        RosaryCycle.Complete(mystery, date, DateTime.Today);
        UpdateCompleteButtonState(mystery, date);
    }

    /// <summary>
    /// Próbuje odczytać rozważanie dla wskazanego dnia oraz tajemnicy z lokalnego pliku JSON pamięci podręcznej offline.
    /// W przypadku braku pliku na urządzeniu lub błędu deserializacji bezpiecznie zwraca wartość <see langword="null"/>.
    /// </summary>
    /// <param name="day">Numer dnia rozważania poszukiwanego w pliku lokalnym (0–31).</param>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej określająca nazwę pliku pamięci podręcznej.</param>
    /// <returns>Obiekt <see cref="LocalMeditation"/> dla wybranego dnia lub <see langword="null"/>, jeśli dane nie są zapisane lokalnie.</returns>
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
    /// Pobiera z serwera API komplet wszystkich dni rozważań dla podanej tajemnicy różańcowej i zapisuje je w lokalnym pliku JSON.
    /// Pozwala to na późniejsze korzystanie z tekstów rozważań w trybie offline bez konieczności ponownego łączenia z siecią.
    /// </summary>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej, dla której mają zostać pobrane wszystkie rozważania.</param>
    /// <returns>Wartość <see langword="true"/>, gdy lista rozważań została pomyślnie pobrana i zapisana na dysku; w przeciwnym razie <see langword="false"/>.</returns>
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
    /// Wyznacza pełną ścieżkę pliku JSON w katalogu danych aplikacji dla wskazanej tajemnicy różańcowej.
    /// Normalizuje nazwę tajemnicy poprzez zamianę spacji na podkreślenia i skrócenie jej do maksymalnie 20 znaków.
    /// </summary>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej służąca do utworzenia bezpiecznej nazwy pliku.</param>
    /// <returns>Pełna ścieżka systemowa do lokalnego pliku JSON z rozważaniami danej tajemnicy.</returns>
    private string GetFileName(string mystery)
    {
        string safeName = mystery.Replace(" ", "_").Substring(0, Math.Min(mystery.Length, 20));
        return Path.Combine(FileSystem.AppDataDirectory, $"meditations_{safeName}.json");
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku przejścia do poprzedniego dnia rozważań.
    /// Zmniejsza licznik dnia z zawinięciem z 0 do 31 (dodatek) i odświeża wyświetlaną treść rozważania.
    /// </summary>
    /// <param name="sender">Przycisk lub element interfejsu wywołujący przejście wstecz.</param>
    /// <param name="e">Argumenty zdarzenia nawigacji między dniami.</param>
    private async void PreviousTapped(object sender, EventArgs e)
    {
        if (--date < 0)
        {
            date = 31;
        }

        UpdateDate();
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku przejścia do następnego dnia rozważań.
    /// Zwiększa licznik dnia z zawinięciem z 31 do 0 (wprowadzenie) i wywołuje przeładowanie treści rozważania.
    /// </summary>
    /// <param name="sender">Przycisk lub element interfejsu wywołujący przejście dalej.</param>
    /// <param name="e">Argumenty zdarzenia nawigacji między dniami.</param>
    private async void NextTapped(object sender, EventArgs e)
    {
        if (++date > 31)
        {
            date = 0;
        }

        UpdateDate();
    }

    /// <summary>
    /// Przekształca kod HTML rozważania na czysty, sformatowany tekst przeznaczony dla systemowego syntezatora mowy (TTS).
    /// Dodaje kropki po nagłówkach dla naturalnych pauz lektora, usuwa znaczniki HTML, dekoduje encje znakowe i redukuje nadmiarowe białe znaki.
    /// </summary>
    /// <param name="html">Ciąg znaków zawierający źródłowy kod HTML rozważania lub <see langword="null"/>.</param>
    /// <returns>Oczyszczony tekst jawny gotowy do podzielenia i odczytania na głos.</returns>
    private static string HtmlToPlainText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return "";
        }

        // nagłówki: kropka, żeby lektor zrobił pauzę
        string t = Regex.Replace(html, @"</h[1-6]\s*>", ".\n", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"</p\s*>|<br\s*/?>|</li\s*>", "\n", RegexOptions.IgnoreCase);
        t = Regex.Replace(t, @"<[^>]+>", "");
        t = WebUtility.HtmlDecode(t).Replace('\u00A0', ' ');
        t = Regex.Replace(t, @"[ \t]+", " ");
        t = Regex.Replace(t, @"\n\s*\n+", "\n");
        return t.Trim();
    }

    /// <summary>
    /// Dzieli długi tekst rozważania na mniejsze fragmenty nieprzekraczające maksymalnego limitu znaków pojedynczego wywołania syntezatora mowy na systemie Android.
    /// Zachowuje podział na akapity, a w przypadku bardzo długich akapitów dzieli je dodatkowo na granicach zdań.
    /// </summary>
    /// <param name="text">Pełny tekst jawny rozważania przeznaczony do podziału na części.</param>
    /// <param name="maxLen">Maksymalna dopuszczalna długość pojedynczego fragmentu tekstu w znakach (domyślnie 3000).</param>
    /// <returns>Kolekcja kolejnych fragmentów tekstu gotowych do sekwencyjnego przekazania do <see cref="TextToSpeech"/>.</returns>
    private static IEnumerable<string> SplitForSpeech(string text, int maxLen = 3000)
    {
        // Android ogranicza długość jednego Speak (~4000 znaków), więc dzielimy po akapitach
        var sb = new System.Text.StringBuilder();
        foreach (var para in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (sb.Length + para.Length + 1 > maxLen && sb.Length > 0)
            {
                yield return sb.ToString();
                sb.Clear();
            }

            if (para.Length > maxLen)
            {
                foreach (var s in Regex.Split(para, @"(?<=[\.\!\?])\s+"))
                {
                    if (sb.Length + s.Length + 1 > maxLen && sb.Length > 0)
                    {
                        yield return sb.ToString();
                        sb.Clear();
                    }

                    sb.Append(s).Append(' ');
                }
            }
            else
            {
                sb.Append(para).Append('\n');
            }
        }

        if (sb.Length > 0)
        {
            yield return sb.ToString();
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku odsłuchiwania rozważania na pasku narzędzi widoku.
    /// Zarządza pauzowaniem i wznawianiem aktywnego odtwarzacza MP3, w pierwszej kolejności próbuje pobrać lub odczytać z pamięci offline nagranie lektorskie MP3, a w razie jego braku uruchamia czytanie tekstu przez polski głos syntezatora TTS.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku audio wywołująca zdarzenie dotknięcia.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void ReadTapped(object sender, TappedEventArgs e)
    {
        // Jeśli gra nagranie różańca -> najpierw zatrzymaj
        if (_activeAudioMode == AudioMode.RosaryDecade)
        {
            StopSpeaking();
        }

        // Jeśli trwa pobieranie lub lektor TTS właśnie czyta -> zatrzymaj
        if (_isLoadingAudio || _isSpeaking)
        {
            StopSpeaking();
            return;
        }

        // Jeśli gra nagranie MP3 -> pauza / wznowienie w tym samym miejscu
        if (_audioPlayer != null)
        {
            if (_audioPlayer.IsPlaying)
            {
                _audioPlayer.Pause();
                _isAudioPaused = true;
                ReadLabel.Text = "▶";
                return;
            }

            if (_isAudioPaused)
            {
                _audioPlayer.Play();
                _isAudioPaused = false;
                ReadLabel.Text = "⏸";
                return;
            }
        }

        _ttsCts = new CancellationTokenSource();
        var token = _ttsCts.Token;
        _activeAudioMode = AudioMode.Meditation;
        _isLoadingAudio = true;
        ReadLabel.Text = "⏳";

        try
        {
            // 1. Spróbuj odtworzyć nagranie MP3 (z lokalnego cache offline lub z serwera WebAPI)
            string? audioPath = await _audioService.GetOrDownloadAudioPathAsync(_currentMystery, date, token);
            token.ThrowIfCancellationRequested();

            if (!string.IsNullOrEmpty(audioPath) && TryStartAudioPlayer(audioPath, AudioMode.Meditation))
            {
                _isLoadingAudio = false;
                return;
            }

            // 2. Fallback: brak nagrania na serwerze lub brak sieci i cache -> systemowy TTS
            _isLoadingAudio = false;
            if (string.IsNullOrWhiteSpace(_plainText))
            {
                _activeAudioMode = AudioMode.None;
                ReadLabel.Text = "🔊";
                return;
            }

            _isSpeaking = true;
            ReadLabel.Text = "⏹";

            var locales = await TextToSpeech.Default.GetLocalesAsync();
            var pl = locales.FirstOrDefault(l => l.Language.StartsWith("pl", StringComparison.OrdinalIgnoreCase));
            var options = new SpeechOptions { Locale = pl };

            foreach (var chunk in SplitForSpeech(_plainText))
            {
                token.ThrowIfCancellationRequested();
                await TextToSpeech.Default.SpeakAsync(chunk, options, token);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Audio/TTS error: {ex.Message}");
            await DisplayAlertAsync("Błąd", "Nie udało się odtworzyć rozważania.", "OK");
        }
        finally
        {
            _isLoadingAudio = false;
            if (_audioPlayer == null && _activeAudioMode == AudioMode.Meditation)
            {
                _isSpeaking = false;
                _activeAudioMode = AudioMode.None;
                ReadLabel.Text = "🔊";
            }
        }
    }

    /// <summary>
    /// Inicjalizuje natywny odtwarzacz audio dla wskazanego pliku MP3 i rozpoczyna jego odtwarzanie.
    /// Zwalnia ewentualny poprzedni odtwarzacz, otwiera strumień pliku, podpina obsługę zakończenia nagrania oraz aktualizuje ikonę przycisku na symbol pauzy.
    /// </summary>
    /// <param name="filePath">Pełna ścieżka lokalna do pliku MP3 z nagraniem.</param>
    /// <param name="mode">Tryb odtwarzania (lektor rozważania lub dziesiątka różańca).</param>
    /// <returns>Wartość <see langword="true"/>, jeśli odtwarzanie pliku MP3 zostało pomyślnie uruchomione; w razie błędu <see langword="false"/>.</returns>
    private bool TryStartAudioPlayer(string filePath, AudioMode mode)
    {
        try
        {
            DisposeAudioPlayer();
            _audioStream = File.OpenRead(filePath);
            _audioPlayer = _audioManager.CreatePlayer(_audioStream);
            _audioPlayer.PlaybackEnded += OnAudioPlaybackEnded;
            _audioPlayer.Play();
            _isAudioPaused = false;
            _activeAudioMode = mode;

            if (mode == AudioMode.RosaryDecade)
            {
                SetRosaryAudioButtonStatus("⏸");
            }
            else
            {
                ReadLabel.Text = "⏸";
            }

            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"MP3 playback error: {ex.Message}");
            DisposeAudioPlayer();
            return false;
        }
    }

    /// <summary>
    /// Obsługuje zdarzenie naturalnego zakończenia odtwarzania strumienia MP3 przez odtwarzacz audio.
    /// W głównym wątku UI zwalnia zasoby odtwarzacza oraz przywraca domyślne ikony przycisków.
    /// </summary>
    /// <param name="sender">Instancja odtwarzacza audio zgłaszająca zakończenie odtwarzania.</param>
    /// <param name="e">Argumenty zdarzenia zakończenia odtwarzania pliku.</param>
    private void OnAudioPlaybackEnded(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            DisposeAudioPlayer();
            _activeAudioMode = AudioMode.None;
            ReadLabel.Text = "🔊";
            SetRosaryAudioButtonStatus(null);
        });
    }

    /// <summary>
    /// Bezpiecznie zatrzymuje odtwarzanie, odpina zdarzenia i zwalnia zasoby niezarządzane odtwarzacza MP3 oraz otwartego strumienia pliku.
    /// Zeruje również flagę wstrzymania nagrania, przygotowując stronę do kolejnego cyklu odtwarzania.
    /// </summary>
    private void DisposeAudioPlayer()
    {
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
    }

    /// <summary>
    /// Natychmiast przerywa wszelką aktywność dźwiękową na stronie — zarówno pobieranie nagrania, czytanie TTS, jak i odtwarzanie pliku MP3.
    /// Anuluje i utylizuje token <see cref="CancellationTokenSource"/>, zwalnia odtwarzacz audio i resetuje etykietę przycisku <c>ReadLabel</c>.
    /// </summary>
    private void StopSpeaking()
    {
        if (_ttsCts is { IsCancellationRequested: false })
        {
            _ttsCts.Cancel();
        }

        _ttsCts?.Dispose();
        _ttsCts = null;
        _isLoadingAudio = false;
        _isSpeaking = false;
        _activeAudioMode = AudioMode.None;
        DisposeAudioPlayer();
        ReadLabel.Text = "🔊";
        SetRosaryAudioButtonStatus(null);
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie opuszczania strony pełnego rozważania.
    /// Gwarantuje zatrzymanie lektora TTS oraz zwolnienie odtwarzacza MP3, aby dźwięk nie grał w tle po zamknięciu widoku.
    /// </summary>
    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        StopSpeaking();
    }
}
