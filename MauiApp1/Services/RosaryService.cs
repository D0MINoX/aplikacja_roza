using MauiApp1.Models;
using MauiApp1.Services;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MauiApp1
{
    /// <summary>
    /// Serwis obsługujący komunikację z kontrolerem <c>api/Rosaries</c> w zakresie przeglądania róż różańcowych, sprawdzania wolnych miejsc w parafiach oraz dołączania do grup modlitewnych.
    /// Dołącza token Bearer JWT z <see cref="AuthService"/> do każdego zapytania HTTP i zapewnia bezpieczną obsługę wyjątków sieciowych.
    /// </summary>
    public class RosaryService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthService _authService;

        /// <summary>
        /// Inicjalizuje serwis róż różańcowych z klientem HTTP oraz usługą autoryzacji przechowującą token sesji JWT.
        /// Umożliwia widokom nawigacji, profilu oraz administracji pobieranie danych o grupach różańcowych użytkownika.
        /// </summary>
        /// <param name="httpClient">Klient HTTP skonfigurowany do komunikacji z serwerem API.</param>
        /// <param name="authService">Serwis uwierzytelniania dostarczający token JWT dla chronionych endpointów.</param>
        public RosaryService(HttpClient httpClient, AuthService authService)
        {
            _httpClient = httpClient;
            _authService = authService;
        }

        /// <summary>
        /// Pobiera z endpointu <c>api/Rosaries/user/{userId}/rosaries</c> listę zatwierdzonych róż różańcowych, do których należy lub którymi opiekuje się wskazany użytkownik.
        /// W przypadku braku aktywnego tokenu JWT, odpowiedzi 404 lub błędu połączenia zwraca pustą kolekcję <see cref="List{RosaryInfo}"/>.
        /// </summary>
        /// <param name="userId">Identyfikator zalogowanego użytkownika, którego grupy różańcowe mają zostać pobrane.</param>
        /// <returns>Lista obiektów <see cref="RosaryInfo"/> przypisanych do użytkownika lub pusta lista w razie niepowodzenia.</returns>
        public async Task<List<RosaryInfo>> GetUserRosariesAsync(int userId)
        {
            try
            {
                string url = $"api/Rosaries/user/{userId}/rosaries";

                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return new List<RosaryInfo>();
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync(url);
                if (response.StatusCode == HttpStatusCode.NotFound || !response.IsSuccessStatusCode)
                {
                    return new List<RosaryInfo>();
                }

                var data = await response.Content.ReadFromJsonAsync<List<RosaryInfo>>();
                return data ?? new List<RosaryInfo>();
            }
            catch (Exception)
            {
                return new List<RosaryInfo>();
            }
        }

        /// <summary>
        /// Pobiera z endpointu <c>api/Rosaries/user/{userId}/pending-rosaries</c> listę róż różańcowych,
        /// w których zgłoszenie wskazanego użytkownika oczekuje na akceptację zelatora.
        /// </summary>
        /// <param name="userId">Identyfikator zalogowanego użytkownika, którego oczekujące prośby mają zostać sprawdzone.</param>
        /// <returns>Lista obiektów <see cref="RosaryInfo"/> oczekujących na zatwierdzenie lub pusta lista w przypadku ich braku bądź błędu sieci.</returns>
        public async Task<List<RosaryInfo>> GetPendingUserRosariesAsync(int userId)
        {
            try
            {
                string url = $"api/Rosaries/user/{userId}/pending-rosaries";

                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return new List<RosaryInfo>();
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync(url);
                if (!response.IsSuccessStatusCode)
                {
                    return new List<RosaryInfo>();
                }

                var data = await response.Content.ReadFromJsonAsync<List<RosaryInfo>>();
                return data ?? new List<RosaryInfo>();
            }
            catch (Exception)
            {
                return new List<RosaryInfo>();
            }
        }

        /// <summary>
        /// Pobiera z serwera pełny wykaz wszystkich róż różańcowych zarejestrowanych w systemie za pośrednictwem endpointu <c>api/Rosaries/rosaries</c>.
        /// Wykorzystywana głównie w widokach administracyjnych oraz zestawieniach głównych zelatorów; w razie błędu zwraca pustą listę.
        /// </summary>
        /// <returns>Pełna lista modeli <see cref="RosaryInfo"/> dostępnych w bazie danych lub pusta lista przy braku autoryzacji bądź błędzie sieci.</returns>
        public async Task<List<RosaryInfo>> GetAllRosariesAsync()
        {
            try
            {
                // Adres Twojego API
                string url = $"api/Rosaries/rosaries";

                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return new List<RosaryInfo>();
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetFromJsonAsync<List<RosaryInfo>>(url);

                return response ?? new List<RosaryInfo>();
            }
            catch (Exception ex)
            {
                return new List<RosaryInfo>();
            }
        }

        /// <summary>
        /// Pobiera listę róż różańcowych posiadających jeszcze wolne miejsca (poniżej kompletu 20 członków) w obrębie wybranej parafii.
        /// Pozwala użytkownikowi na ekranie dołączania do róży wybrać grupę modlitewną działającą przy jego parafii.
        /// </summary>
        /// <param name="parishId">Identyfikator parafii, dla której wyszukiwane są otwarte róże różańcowe.</param>
        /// <returns>Kolekcja dostępnych róż <see cref="RosaryInfo"/> w danej parafii lub pusta lista w przypadku błędu połączenia.</returns>
        public async Task<List<RosaryInfo>> GetAvailableRosariesAsync(int parishId)
        {
            try
            {
                // Adres Twojego API
                string url = $"api/Rosaries/available-rosaries/{parishId}";

                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return new List<RosaryInfo>();
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetFromJsonAsync<List<RosaryInfo>>(url);

                return response ?? new List<RosaryInfo>();
            }
            catch (Exception ex)
            {
                return new List<RosaryInfo>();
            }
        }

        /// <summary>
        /// Wysyła na serwer prośbę o dołączenie wskazanego użytkownika do wybranej róży różańcowej poprzez endpoint <c>api/Rosaries/JoinRosary</c>.
        /// Po zapisaniu zgłoszenia członkostwo oczekuje na weryfikację i zatwierdzenie przez zelatora róży lub administratora.
        /// </summary>
        /// <param name="UserId">Identyfikator użytkownika zgłaszającego chęć przystąpienia do róży różańcowej.</param>
        /// <param name="RosaryId">Identyfikator wybranej róży różańcowej, do której użytkownik chce dołączyć.</param>
        /// <returns>Krotka zawierająca flagę sukcesu (<c>IsSuccess</c>) oraz ewentualny komunikat błędu zwrócony przez API lub warstwę sieciową.</returns>
        public async Task<(bool IsSuccess, string ErrorMessage)> JoinRosaryAsync(int UserId, int RosaryId)
        {
            string url = $"api/Rosaries/JoinRosary";
            var requestData = new { UserId = UserId, RosaryId = RosaryId };
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Błąd dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.PostAsJsonAsync(url, requestData);
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    string cleaned = string.IsNullOrWhiteSpace(errorContent)
                        ? "Nieznany błąd serwera"
                        : errorContent.Trim().Trim('"');
                    return (false, cleaned);
                }
                return (true, null);
            }
            catch (Exception ex)
            {
                return (false, $"Błąd sieci: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera z endpointu <c>api/Rosaries/rosary/{RosaryId}/Name</c> tekstową nazwę konkretnej róży różańcowej na podstawie jej identyfikatora.
        /// Używana do wyświetlania nagłówka grupy w widokach mojej róży, wiadomości oraz panelu zelatora.
        /// </summary>
        /// <param name="RosaryId">Identyfikator róży różańcowej, której nazwa ma zostać odczytana z serwera.</param>
        /// <returns>Nazwa róży różańcowej zwrócona przez API, <c>"Błąd dostępu"</c> przy braku tokenu JWT lub <c>"error"</c> w razie wyjątku sieciowego.</returns>
        public async Task<string> GetNameAsync(int RosaryId)
        {
            try
            {
                string url = $"api/Rosaries/rosary/{RosaryId}/Name";

                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return "Błąd dostępu";
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetStringAsync(url);

                return response;
            }
            catch (Exception ex)
            {
                return "error";
            }
        }
    }
}
