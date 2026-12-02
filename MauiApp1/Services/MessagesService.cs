using MauiApp1.Models;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace MauiApp1.Services
{
    /// <summary>
    /// Serwis odpowiedzialny za wymianę ogłoszeń i wiadomości wewnątrz róż różańcowych oraz pobieranie list zewnętrznych odbiorców SMS.
    /// Wszystkie operacje komunikują się z kontrolerem <c>api/Messages</c> z wykorzystaniem autoryzacji Bearer JWT zalogowanego użytkownika.
    /// </summary>
    public class MessagesService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthService _authService;

        /// <summary>
        /// Inicjalizuje serwis wiadomości z klientem HTTP oraz serwisem uwierzytelniania przechowującym token JWT.
        /// Zapewnia bezpieczny dostęp do komunikatów publikowanych w obrębie poszczególnych róż różańcowych.
        /// </summary>
        /// <param name="httpClient">Klient HTTP skonfigurowany do komunikacji z serwerem API.</param>
        /// <param name="authService">Serwis autoryzacji dostarczający token dostępowy bieżącej sesji.</param>
        public MessagesService(HttpClient httpClient, AuthService authService)
        {
            _httpClient = httpClient;
            _authService = authService;
        }

        /// <summary>
        /// Pobiera z serwera listę wiadomości i ogłoszeń duszpasterskich przypisanych do wskazanej róży różańcowej.
        /// Wymaga ważnego tokenu JWT; odpowiedź 404 (brak wiadomości w starszej wersji API) traktuje jako pustą listę, a inne błędy zwraca z czytelnym opisem.
        /// </summary>
        /// <param name="rosaryId">Identyfikator róży różańcowej, której historia wiadomości ma zostać odczytana.</param>
        /// <returns>Krotka zawierająca flagę powodzenia, listę obiektów <see cref="RosaryMessage"/> (lub <c>null</c> przy błędzie) oraz ewentualny opis błędu.</returns>
        public async Task<(bool isSuccess, List<RosaryMessage> Data, string ErrorMessage)> GetMessagesAsync(int rosaryId)
        {
            string url = $"api/Messages/getMessages/{rosaryId}";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Błąd dostępu");
                }

                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<RosaryMessage>>();
                    return (true, data ?? new List<RosaryMessage>(), null);
                }

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    return (true, new List<RosaryMessage>(), null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, null, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                return (false, null, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Publikuje na serwerze nową wiadomość skierowaną do członków wybranej róży różańcowej poprzez endpoint <c>api/Messages/newMessage</c>,
        /// zwracając szczegółowy komunikat błędu w przypadku braku uprawnień, niepoprawnych danych lub problemu z siecią.
        /// </summary>
        /// <param name="message">Obiekt <see cref="RosaryMessage"/> zawierający identyfikator róży, tytuł oraz treść wysyłanego ogłoszenia.</param>
        /// <returns>Krotka zawierająca flagę powodzenia (<c>IsSuccess</c>) oraz ewentualny komunikat błędu dla użytkownika (<c>ErrorMessage</c>).</returns>
        public async Task<(bool IsSuccess, string ErrorMessage)> NewMessageWithErrorAsync(RosaryMessage message)
        {
            try
            {
                string url = $"api/Messages/newMessage";
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak aktywnej sesji użytkownika. Zaloguj się ponownie.");
                }

                var response = await _httpClient.PostAsJsonAsync(url, message);
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    return (false, "Nie masz uprawnień do wysyłania wiadomości w tej róży.");
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                string cleaned = string.IsNullOrWhiteSpace(errorContent)
                    ? $"Błąd serwera ({(int)response.StatusCode})."
                    : errorContent.Trim().Trim('"');
                return (false, cleaned);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd wysyłania wiadomości: {ex.Message}");
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Publikuje na serwerze nową wiadomość skierowaną do członków wybranej róży różańcowej poprzez endpoint <c>api/Messages/newMessage</c>.
        /// Operacja jest wykonywana przez uprawnionego zelatora lub administratora przy użyciu autoryzacji tokenem Bearer JWT.
        /// </summary>
        /// <param name="message">Obiekt <see cref="RosaryMessage"/> zawierający identyfikator róży, tytuł oraz treść wysyłanego ogłoszenia.</param>
        /// <returns><c>true</c>, gdy wiadomość została pomyślnie zapisana na serwerze; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> NewMessageAsync(RosaryMessage message)
        {
            var result = await NewMessageWithErrorAsync(message);
            return result.IsSuccess;
        }

        /// <summary>
        /// Usuwa wskazane ogłoszenie róży różańcowej poprzez endpoint <c>api/Messages/deleteMessage/{messageId}</c>.
        /// Operacja jest dostępna dla uprawnionych liderów (administrator, główny zelator, zelator róży z prawem wysyłki).
        /// </summary>
        /// <param name="messageId">Identyfikator usuwanego ogłoszenia.</param>
        /// <returns>Krotka z flagą powodzenia oraz ewentualnym komunikatem błędu.</returns>
        public async Task<(bool IsSuccess, string? ErrorMessage)> DeleteMessageAsync(int messageId)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak aktywnej sesji użytkownika.");
                }

                var response = await _httpClient.DeleteAsync($"api/Messages/deleteMessage/{messageId}");
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    return (false, "Brak uprawnień do usunięcia tego ogłoszenia.");
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera ({(int)response.StatusCode})." : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd usuwania wiadomości: {ex.Message}");
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera z API uproszczoną listę samych numerów telefonów członków zewnętrznych należących do wskazanej róży różańcowej.
        /// Wykorzystywana podczas masowego rozsyłania komunikatów SMS z urządzenia zelatora; w razie błędu lub braku sesji zwraca pustą kolekcję.
        /// </summary>
        /// <param name="rosaryId">Identyfikator róży różańcowej, dla której pobierane są numery telefonów odbiorców SMS.</param>
        /// <returns>Lista ciągów znaków zawierających numery telefonów lub pusta lista <see cref="List{String}"/> w przypadku błędu.</returns>
        public async Task<List<string>> getExternalNumbers(int rosaryId)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return new List<string>();
                }

                var phones = await _httpClient.GetFromJsonAsync<List<string>>($"api/Messages/GetExternalNumbers/{rosaryId}");

                return phones ?? new List<string>();
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"Błąd sieciowy: {ex.Message}");
                return new List<string>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd deserializacji: {ex.Message}");
                return new List<string>();
            }
        }

        /// <summary>
        /// Pobiera z endpointu <c>api/Messages/GetAdminExternalNumbers/{rosaryId}</c> pełną listę rekordów zewnętrznych numerów telefonów wraz z imionami i nazwiskami.
        /// Przeznaczona dla widoków administracyjnych i zelatorskich umożliwiających podgląd, edycję oraz usuwanie członków zewnętrznych róży.
        /// </summary>
        /// <param name="rosaryId">Identyfikator róży różańcowej, której zewnętrzni członkowie mają zostać pobrani.</param>
        /// <returns>Kolekcja obiektów <see cref="ExternalNumber"/> przypisanych do róży lub pusta lista w razie braku dostępu bądź błędu sieci.</returns>
        public async Task<List<ExternalNumber>> getAdminExternalNumbers(int rosaryId)
        {
            try
            {
                //weryfikacja admin dodać
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return new List<ExternalNumber>();
                }

                var phones = await _httpClient.GetFromJsonAsync<List<ExternalNumber>>($"api/Messages/GetAdminExternalNumbers/{rosaryId}");

                return phones ?? new List<ExternalNumber>();
            }
            catch (HttpRequestException ex)
            {
                Debug.WriteLine($"Błąd sieciowy: {ex.Message}");
                return new List<ExternalNumber>();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd deserializacji: {ex.Message}");
                return new List<ExternalNumber>();
            }
        }
    }
}
