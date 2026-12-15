using System.Collections.Concurrent;
using System.Diagnostics;

namespace MauiApp1.Services
{
    /// <summary>
    /// Serwis zarządzający pobieraniem z API oraz lokalną pamięcią podręczną offline nagrań audio MP3 dla 30-dniowego cyklu rozważań różańcowych.
    /// Organizuje pliki dźwiękowe w podkatalogach odpowiadających dwudziestu tajemnicom różańca, weryfikuje minimalny rozmiar plików i synchronizuje pobieranie w tle.
    /// </summary>
    public class MeditationAudioService
    {
        public const string AutoDownloadAudioPreferenceKey = "AutoDownloadAudio";

        /// <summary>
        /// Uporządkowana lista 20 oficjalnych nazw tajemnic różańcowych obsługiwanych przez moduł nagrań audio MP3.
        /// </summary>
        public static IReadOnlyList<string> MysteryTitles { get; } = new List<string>
        {
            "Zwiastowanie Najświętszej Maryi Pannie",
            "Nawiedzenie św. Elżbiety",
            "Narodzenie Pana Jezusa",
            "Ofiarowanie Pana Jezusa w świątyni",
            "Odnalezienie Pana Jezusa w świątyni",
            "Chrzest Pana Jezusa w Jordanie",
            "Objawienie się Pana Jezusa w Kanie Galilejskiej",
            "Głoszenie Królestwa Bożego i wzywanie do nawrócenia",
            "Przemienienie na górze Tabor",
            "Ustanowienie Eucharystii",
            "Modlitwa Pana Jezusa w Ogrójcu",
            "Biczowanie Pana Jezusa",
            "Cierniem ukoronowanie Pana Jezusa",
            "Dźwiganie krzyża na Kalwarię",
            "Ukrzyżowanie i śmierć Pana Jezusa",
            "Zmartwychwstanie Pana Jezusa",
            "Wniebowstąpienie Pana Jezusa",
            "Zesłanie Ducha Świętego",
            "Wniebowzięcie Najświętszej Maryi Panny",
            "Ukoronowanie Najświętszej Maryi Panny na Królową Nieba i Ziemi"
        };

        private static readonly Dictionary<string, string> MysteryFolders = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Zwiastowanie Najświętszej Maryi Pannie"] = "01_Zwiastowanie",
            ["Nawiedzenie św. Elżbiety"] = "02_Nawiedzenie",
            ["Narodzenie Pana Jezusa"] = "03_Narodzenie",
            ["Ofiarowanie Pana Jezusa w świątyni"] = "04_Ofiarowanie",
            ["Odnalezienie Pana Jezusa w świątyni"] = "05_Odnalezienie",
            ["Chrzest Pana Jezusa w Jordanie"] = "06_Chrzest_w_Jordanie",
            ["Objawienie się Pana Jezusa w Kanie Galilejskiej"] = "07_Kana_Galilejska",
            ["Głoszenie Królestwa Bożego i wzywanie do nawrócenia"] = "08_Gloszenie_Krolestwa",
            ["Przemienienie na górze Tabor"] = "09_Przemienienie_Tabor",
            ["Ustanowienie Eucharystii"] = "10_Ustanowienie_Eucharystii",
            ["Modlitwa Pana Jezusa w Ogrójcu"] = "11_Modlitwa_w_Ogrojcu",
            ["Biczowanie Pana Jezusa"] = "12_Biczowanie",
            ["Cierniem ukoronowanie Pana Jezusa"] = "13_Cierniem_ukoronowanie",
            ["Dźwiganie krzyża na Kalwarię"] = "14_Droga_krzyzowa",
            ["Ukrzyżowanie i śmierć Pana Jezusa"] = "15_Ukrzyzowanie",
            ["Zmartwychwstanie Pana Jezusa"] = "16_Zmartwychwstanie",
            ["Wniebowstąpienie Pana Jezusa"] = "17_Wniebowstapienie",
            ["Zesłanie Ducha Świętego"] = "18_Zeslanie_Ducha_Swietego",
            ["Wniebowzięcie Najświętszej Maryi Panny"] = "19_Wniebowziecie",
            ["Ukoronowanie Najświętszej Maryi Panny na Królową Nieba i Ziemi"] = "20_Ukoronowanie"
        };

        private const long MinValidAudioBytes = 10_000;
        private readonly HttpClient _httpClient;
        private readonly string _cacheRoot;
        private readonly ConcurrentDictionary<string, byte> _activeMysteryDownloads = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Inicjalizuje serwis obsługi audio rozważań z klientem HTTP oraz ustala ścieżkę głównego folderu cache (<c>audio_cache</c>) w katalogu danych aplikacji.
        /// Katalog ten służy do trwałego przechowywania plików MP3 na urządzeniu, umożliwiając odsłuchiwanie rozważań w trybie offline.
        /// </summary>
        /// <param name="httpClient">Klient HTTP skonfigurowany z adresem bazowym serwera udostępniającego strumienie audio rozważań.</param>
        public MeditationAudioService(HttpClient httpClient)
        {
            _httpClient = httpClient;
            _cacheRoot = Path.Combine(FileSystem.AppDataDirectory, "audio_cache");
        }

        /// <summary>
        /// Sprawdza, czy komplet nagrań MP3 dla wszystkich dni cyklu (od dnia 0 do dnia 31) danej tajemnicy różańcowej znajduje się już w pamięci offline.
        /// Każdy plik jest weryfikowany pod kątem istnienia na dysku oraz przekroczenia minimalnego progu rozmiaru poprawnych danych audio.
        /// </summary>
        /// <param name="mysteryTitle">Pełna nazwa tajemnicy różańcowej, dla której sprawdzana jest kompletność pamięci podręcznej.</param>
        /// <returns><c>true</c>, jeżeli wszystkie 32 pliki audio dla wskazanej tajemnicy są zapisane lokalnie; w przeciwnym razie <c>false</c>.</returns>
        public bool IsMysteryFullyCached(string mysteryTitle)
        {
            if (string.IsNullOrWhiteSpace(mysteryTitle))
            {
                return false;
            }

            for (int day = 0; day <= 31; day++)
            {
                if (GetCachedFilePath(mysteryTitle, day) == null)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Uruchamia nieblokujące zadanie w tle pobierające wszystkie brakujące pliki MP3 dla wskazanej tajemnicy różańcowej.
        /// Wykorzystuje współbieżny słownik blokad, aby zapobiec wielokrotnemu równoległemu pobieraniu tej samej tajemnicy przy szybkim przełączaniu widoków.
        /// </summary>
        /// <param name="mysteryTitle">Pełna nazwa tajemnicy różańcowej, której nagrania mają zostać pobrane do pamięci offline.</param>
        /// <param name="priorityDay">Opcjonalny numer dnia (0–31), który ma zostać pobrany w pierwszej kolejności przed pozostałymi dniami miesiąca.</param>
        public void EnsureMysteryAudioDownloadedInBackground(string mysteryTitle, int priorityDay = -1)
        {
            if (string.IsNullOrWhiteSpace(mysteryTitle))
            {
                return;
            }

            string key = ResolveFolderKey(mysteryTitle);
            if (IsMysteryFullyCached(mysteryTitle))
            {
                return;
            }

            if (!_activeMysteryDownloads.TryAdd(key, 0))
            {
                return;
            }

            _ = Task.Run(async () =>
            {
                try
                {
                    await DownloadAllAudioForMysteryAsync(mysteryTitle, priorityDay);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"### BŁĄD POBIERANIA AUDIO TAJEMNICY: {ex.Message}");
                }
                finally
                {
                    _activeMysteryDownloads.TryRemove(key, out _);
                }
            });
        }

        /// <summary>
        /// Pobiera sekwencyjnie z serwera wszystkie brakujące pliki audio MP3 dla wybranej tajemnicy, zaczynając od opcjonalnego dnia priorytetowego.
        /// Przerywa działanie w razie wyłączenia przez użytkownika opcji automatycznego pobierania w <see cref="Preferences"/> lub po wystąpieniu trzech kolejnych błędów sieciowych.
        /// </summary>
        /// <param name="mysteryTitle">Pełna nazwa tajemnicy różańcowej, dla której pobierany jest zestaw nagrań.</param>
        /// <param name="priorityDay">Numer dnia cyklu (0–31) umieszczany na początku kolejki pobierania lub wartość ujemna przy braku priorytetu.</param>
        /// <param name="cancellationToken">Token anulowania pozwalający na bezpieczne przerwanie operacji pobierania.</param>
        /// <returns>Liczba nowych plików audio MP3, które zostały faktycznie pobrane z serwera i zapisane w pamięci podręcznej podczas wywołania.</returns>
        public async Task<int> DownloadAllAudioForMysteryAsync(string mysteryTitle, int priorityDay = -1, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(mysteryTitle))
            {
                return 0;
            }

            var daysOrder = new List<int>(32);
            if (priorityDay is >= 0 and <= 31)
            {
                daysOrder.Add(priorityDay);
            }

            for (int day = 0; day <= 31; day++)
            {
                if (day != priorityDay)
                {
                    daysOrder.Add(day);
                }
            }

            int downloadedCount = 0;
            int consecutiveFailures = 0;

            foreach (int day in daysOrder)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Jeśli użytkownik wyłączył przełącznik w trakcie pobierania, przerwij grzecznie
                if (!Preferences.Default.Get(AutoDownloadAudioPreferenceKey, false))
                {
                    break;
                }

                if (GetCachedFilePath(mysteryTitle, day) != null)
                {
                    consecutiveFailures = 0;
                    continue;
                }

                string? path = await GetOrDownloadAudioPathAsync(mysteryTitle, day, cancellationToken);
                if (path != null)
                {
                    downloadedCount++;
                    consecutiveFailures = 0;
                }
                else
                {
                    consecutiveFailures++;
                    // Jeśli np. brak sieci lub serwer nie ma jeszcze plików audio, nie męcz 32 razy
                    if (consecutiveFailures >= 3)
                    {
                        break;
                    }
                }
            }

            return downloadedCount;
        }

        /// <summary>
        /// Sprawdza, czy dla danej tajemnicy i dnia cyklu istnieje w lokalnym katalogu cache poprawny, nieuszkodzony plik MP3.
        /// Odrzuca pliki mniejsze niż zdefiniowany próg <c>MinValidAudioBytes</c>, chroniąc odtwarzacz przed niekompletnymi pobraniami.
        /// </summary>
        /// <param name="mysteryTitle">Pełna nazwa tajemnicy różańcowej identyfikująca podkatalog w pamięci podręcznej.</param>
        /// <param name="day">Numer dnia rozważania (od 0 do 31) odpowiadający nazwie pliku <c>dzien_XX.mp3</c>.</param>
        /// <returns>Pełna ścieżka systemowa do lokalnego pliku MP3 lub <c>null</c>, gdy plik nie istnieje albo jest niekompletny.</returns>
        public string? GetCachedFilePath(string mysteryTitle, int day)
        {
            if (day < 0 || day > 31 || string.IsNullOrWhiteSpace(mysteryTitle))
            {
                return null;
            }

            string folder = ResolveFolderKey(mysteryTitle);
            string path = Path.Combine(_cacheRoot, folder, $"dzien_{day:D2}.mp3");
            if (File.Exists(path) && new FileInfo(path).Length >= MinValidAudioBytes)
            {
                return path;
            }

            return null;
        }

        /// <summary>
        /// Usuwa lokalnie zbuforowany plik MP3 dla wskazanej tajemnicy i dnia, wymuszając pobranie nowej wersji nagrania z serwera przy kolejnym odtwarzaniu.
        /// </summary>
        /// <param name="mysteryTitle">Pełna nazwa tajemnicy różańcowej identyfikująca podkatalog w pamięci podręcznej.</param>
        /// <param name="day">Numer dnia rozważania (od 0 do 31), którego plik cache ma zostać unieważniony.</param>
        public void InvalidateCachedAudio(string mysteryTitle, int day)
        {
            if (day < 0 || day > 31 || string.IsNullOrWhiteSpace(mysteryTitle))
            {
                return;
            }

            string folder = ResolveFolderKey(mysteryTitle);
            string path = Path.Combine(_cacheRoot, folder, $"dzien_{day:D2}.mp3");
            SafeDelete(path);
        }

        /// <summary>
        /// Udostępnia ścieżkę do nagrania MP3 dla wybranej tajemnicy i dnia, zwracając natychmiast plik z cache offline lub pobierając go strumieniowo z endpointu <c>api/meditations/audio</c>.
        /// Zapisuje pobierany strumień najpierw do pliku tymczasowego z 25-sekundowym limitem czasu i podmienia plik docelowy dopiero po pozytywnej weryfikacji rozmiaru.
        /// </summary>
        /// <param name="mysteryTitle">Pełny tytuł tajemnicy różańcowej przekazywany do pamięci podręcznej oraz zapytania HTTP.</param>
        /// <param name="day">Numer dnia cyklu (0–31), dla którego ma zostać udostępnione nagranie audio.</param>
        /// <param name="cancellationToken">Token anulowania umożliwiający przerwanie transferu strumienia z serwera.</param>
        /// <returns>Lokalna ścieżka do gotowego do odtworzenia pliku MP3 lub <c>null</c>, gdy pobranie nie powiodło się.</returns>
        public async Task<string?> GetOrDownloadAudioPathAsync(string mysteryTitle, int day, CancellationToken cancellationToken = default)
        {
            if (day < 0 || day > 31 || string.IsNullOrWhiteSpace(mysteryTitle))
            {
                return null;
            }

            string? cached = GetCachedFilePath(mysteryTitle, day);
            if (cached != null)
            {
                return cached;
            }

            string folder = ResolveFolderKey(mysteryTitle);
            string mysteryDir = Path.Combine(_cacheRoot, folder);
            Directory.CreateDirectory(mysteryDir);

            string finalPath = Path.Combine(mysteryDir, $"dzien_{day:D2}.mp3");
            string tempPath = Path.Combine(mysteryDir, $".dzien_{day:D2}.{Guid.NewGuid():N}.tmp");

            try
            {
                string url = $"api/meditations/audio?date={day}&title={Uri.EscapeDataString(mysteryTitle.Trim())}";
                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(25));

                using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);
                if (!response.IsSuccessStatusCode)
                {
                    Debug.WriteLine($"### AUDIO API ({response.StatusCode}) dla {mysteryTitle} dzień {day}");
                    return null;
                }

                await using (var remoteStream = await response.Content.ReadAsStreamAsync(timeoutCts.Token))
                await using (var localStream = File.Create(tempPath))
                {
                    await remoteStream.CopyToAsync(localStream, timeoutCts.Token);
                }

                if (new FileInfo(tempPath).Length < MinValidAudioBytes)
                {
                    SafeDelete(tempPath);
                    return null;
                }

                File.Move(tempPath, finalPath, overwrite: true);
                return finalPath;
            }
            catch (OperationCanceledException)
            {
                SafeDelete(tempPath);
                throw;
            }
            catch (Exception ex)
            {
                SafeDelete(tempPath);
                Debug.WriteLine($"### BŁĄD POBIERANIA AUDIO: {ex.Message}");
                return null;
            }
        }

        private const string RosaryDecadeFileName = "dziesiatka.mp3";
        private const string RosaryDecadeETagKey = "RosaryDecadeAudioETag";

        /// <summary>
        /// Zwraca lokalną ścieżkę do nagrania dziesiątki różańca (<c>dziesiatka.mp3</c>).
        /// Jeśli plik jest już w cache offline, sprawdza warunkowo (ETag / If-None-Match), czy na serwerze nie pojawiła się nowsza wersja;
        /// w razie braku połączenia zwraca lokalną kopię offline.
        /// </summary>
        public async Task<string?> GetOrDownloadRosaryDecadeAudioPathAsync(CancellationToken cancellationToken = default)
        {
            Directory.CreateDirectory(_cacheRoot);
            string finalPath = Path.Combine(_cacheRoot, RosaryDecadeFileName);
            bool hasCached = File.Exists(finalPath) && new FileInfo(finalPath).Length >= MinValidAudioBytes;
            string cachedEtag = hasCached ? Preferences.Default.Get(RosaryDecadeETagKey, string.Empty) : string.Empty;

            string tempPath = Path.Combine(_cacheRoot, $".dziesiatka.{Guid.NewGuid():N}.tmp");

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "api/meditations/audio/rosary-decade");
                if (!string.IsNullOrWhiteSpace(cachedEtag))
                {
                    request.Headers.TryAddWithoutValidation("If-None-Match", cachedEtag);
                }

                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(hasCached ? 6 : 30));

                using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutCts.Token);

                if (response.StatusCode == System.Net.HttpStatusCode.NotModified && hasCached)
                {
                    return finalPath;
                }

                if (!response.IsSuccessStatusCode)
                {
                    Debug.WriteLine($"### ROSARY DECADE AUDIO API ({response.StatusCode})");
                    return hasCached ? finalPath : null;
                }

                await using (var remoteStream = await response.Content.ReadAsStreamAsync(timeoutCts.Token))
                await using (var localStream = File.Create(tempPath))
                {
                    await remoteStream.CopyToAsync(localStream, timeoutCts.Token);
                }

                if (new FileInfo(tempPath).Length < MinValidAudioBytes)
                {
                    SafeDelete(tempPath);
                    return hasCached ? finalPath : null;
                }

                File.Move(tempPath, finalPath, overwrite: true);
                if (response.Headers.ETag != null)
                {
                    Preferences.Default.Set(RosaryDecadeETagKey, response.Headers.ETag.ToString());
                }

                return finalPath;
            }
            catch (OperationCanceledException)
            {
                SafeDelete(tempPath);
                if (!cancellationToken.IsCancellationRequested && hasCached)
                {
                    return finalPath;
                }
                throw;
            }
            catch (Exception ex)
            {
                SafeDelete(tempPath);
                Debug.WriteLine($"### BŁĄD POBIERANIA AUDIO DZIESIĄTKI: {ex.Message}");
                return hasCached ? finalPath : null;
            }
        }

        /// <summary>
        /// Mapuje pełną polską nazwę tajemnicy różańcowej na ustaloną, bezpieczną nazwę podkatalogu w systemie plików (np. <c>01_Zwiastowanie</c>).
        /// Jeżeli tytuł nie występuje w słowniku predefiniowanym, tworzy znormalizowaną nazwę zastępczą pozbawioną spacji i ograniczoną do 24 znaków.
        /// </summary>
        /// <param name="mysteryTitle">Tytuł tajemnicy różańcowej, dla którego wyznaczana jest nazwa folderu cache.</param>
        /// <returns>Bezpieczna nazwa podkatalogu przeznaczona do łączenia ze ścieżką bazową pamięci podręcznej.</returns>
        private static string ResolveFolderKey(string mysteryTitle)
        {
            if (MysteryFolders.TryGetValue(mysteryTitle.Trim(), out string? known))
            {
                return known;
            }

            string trimmed = mysteryTitle.Trim();
            string safe = trimmed.Replace(" ", "_");
            return safe.Length > 24 ? safe.Substring(0, 24) : safe;
        }

        /// <summary>
        /// Usuwa z dysku pomocniczy plik tymczasowy pozostały po przerwanym lub nieudanym pobieraniu nagrania audio.
        /// Wszelkie wyjątki wejścia/wyjścia są bezpiecznie wyciszane, aby nie zakłócać obsługi głównego wyjątku sieciowego.
        /// </summary>
        /// <param name="path">Pełna ścieżka pliku tymczasowego przeznaczonego do usunięcia.</param>
        private static void SafeDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch
            {
            }
        }
    }
}
