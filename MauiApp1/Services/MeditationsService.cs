using MauiApp1.Models;
using MauiApp1.Services;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MauiApp1
{
    /// <summary>
    /// Serwis obsługujący komunikację z serwerem API w zakresie pobierania tekstów rozważań różańcowych oraz rejestrowania odmówionej modlitwy.
    /// Dostarcza dane zarówno dla pojedynczych dni 30-dniowego cyklu tajemnicy, jak i pełnych zestawów rozważań wykorzystywanych do zapisu w pamięci lokalnej offline.
    /// </summary>
    public class MeditationsService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthService _authService;

        /// <summary>
        /// Inicjalizuje serwis rozważań różańcowych z klientem HTTP oraz usługą uwierzytelniania JWT.
        /// Pozwala na publiczne pobieranie tekstów medytacji oraz autoryzowane rejestrowanie postępów modlitewnych zalogowanych użytkowników.
        /// </summary>
        /// <param name="httpClient">Klient HTTP skonfigurowany z adresem bazowym API rozważań.</param>
        /// <param name="authService">Serwis autoryzacji udostępniający token JWT przy zapisie odmówionej modlitwy.</param>
        public MeditationsService(HttpClient httpClient, AuthService authService)
        {
            _httpClient = httpClient;
            _authService = authService;
        }

        /// <summary>
        /// Pobiera z endpointu <c>api/meditations/search</c> pojedyncze rozważanie różańcowe dopasowane do wskazanego dnia cyklu oraz tytułu tajemnicy.
        /// W przypadku braku połączenia z siecią lub błędu deserializacji bezpiecznie przechwytuje wyjątek i zwraca <c>null</c>, umożliwiając widokowi użycie danych offline.
        /// </summary>
        /// <param name="date">Numer dnia w cyklu miesięcznym (od 0 dla wstępu do 31), dla którego pobierane jest rozważanie.</param>
        /// <param name="title">Pełna nazwa tajemnicy różańcowej przekazywana jako zakodowany parametr zapytania URL.</param>
        /// <returns>Obiekt <see cref="LocalMeditation"/> zawierający tekst i metadane rozważania lub <c>null</c>, gdy nie udało się pobrać danych.</returns>
        public async Task<LocalMeditation> GetMeditationData(int date, string title)
        {
            try
            {
                var meditation = await _httpClient.GetFromJsonAsync<List<LocalMeditation>>(
                    $"api/meditations/search?date={date}&title={Uri.EscapeDataString(title)}");

                return meditation?.FirstOrDefault();
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"### BŁĄD API: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                // Obsługa błędów sieciowych/deserializacji
                Debug.WriteLine($"### BŁĄD KRYTYCZNY: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Pobiera z serwera wszystkie rozważania przypisane do danej tajemnicy różańcowej z całego cyklu miesięcznego w jednym zapytaniu HTTP.
        /// Służy m.in. do wstępnego zbuforowania pełnego zestawu tekstów tajemnicy w lokalnej pamięci urządzenia na potrzeby pracy offline.
        /// </summary>
        /// <param name="title">Pełna nazwa tajemnicy różańcowej, dla której mają zostać pobrane wszystkie dni rozważań.</param>
        /// <returns>Lista obiektów <see cref="LocalMeditation"/> dla podanej tajemnicy (pusta lista, gdy serwer nic nie zwrócił) lub <c>null</c> w razie błędu połączenia.</returns>
        public async Task<List<LocalMeditation>> GetAllMeditationsForMystery(string title)
        {
            try
            {
                string url = $"api/meditations/search?title={Uri.EscapeDataString(title)}";

                var meditations = await _httpClient.GetFromJsonAsync<List<LocalMeditation>>(url);
                return meditations ?? new List<LocalMeditation>();
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"### BŁĄD API: {ex.Message}");
                return null;
            }
            catch (Exception ex)
            {
                // Obsługa błędów sieciowych/deserializacji
                Debug.WriteLine($"### BŁĄD KRYTYCZNY: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Przesyła do endpointu <c>api/meditations/RecordPrayer</c> potwierdzenie odmówienia dziesiątki lub rozważania różańca przez zalogowanego użytkownika.
        /// Dołącza token Bearer JWT z <see cref="AuthService"/> (jeśli jest dostępny), pozwalając serwerowi zaktualizować statystyki modlitwy członka róży.
        /// </summary>
        /// <param name="userId">Identyfikator użytkownika, dla którego rejestrowane jest odmówienie modlitwy.</param>
        /// <param name="date">Data i godzina ukończenia modlitwy formatowana do postaci ISO przed wysyłką do API.</param>
        /// <returns><c>true</c>, jeżeli serwer potwierdził zapisanie modlitwy kodem sukcesu; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> RecordPrayerAsync(int userId, DateTime date)
        {
            try
            {
                var requestPayload = new
                {
                    UserId = userId,
                    Date = date.ToString("yyyy-MM-ddTHH:mm:ss")
                };

                var token = _authService.Token;
                if (!string.IsNullOrEmpty(token))
                {
                    _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                }

                var response = await _httpClient.PostAsJsonAsync("api/meditations/RecordPrayer", requestPayload);

                if (response.IsSuccessStatusCode)
                {
                    Debug.WriteLine("### MODLITWA ZAREJESTROWANA POMYŚLNIE");
                    return true;
                }
                else
                {
                    var errorResponse = await response.Content.ReadAsStringAsync();
                    Debug.WriteLine($"### BŁĄD API ({response.StatusCode}): {errorResponse}");
                    return false;
                }
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"### BŁĄD SIECI / HTTP: {ex.Message}");
                return false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"### BŁĄD KRYTYCZNY ZAPISU: {ex.Message}");
                return false;
            }
        }
    }
}
