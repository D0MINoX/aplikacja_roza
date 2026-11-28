using MauiApp1.Models;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MauiApp1.Services
{
    /// <summary>
    /// Serwis obsługujący moduł zgłaszania błędów przez użytkowników aplikacji oraz zarządzania zgłoszeniami w panelu administratora.
    /// Umożliwia anonimowe lub zalogowane przesyłanie raportów o problemach oraz autoryzowany (JWT) odczyt i zmianę statusów zgłoszeń na serwerze API.
    /// </summary>
    public class ErrorService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthService _authService;

        /// <summary>
        /// Inicjalizuje serwis zgłoszeń błędów z klientem HTTP oraz serwisem autoryzacji JWT.
        /// Pozwala na wykonywanie zarówno publicznych zapytań zgłaszających błędy, jak i chronionych operacji administracyjnych.
        /// </summary>
        /// <param name="httpClient">Klient HTTP skonfigurowany do komunikacji z serwerem API.</param>
        /// <param name="authService">Serwis autoryzacji dostarczający token JWT dla endpointów administracyjnych.</param>
        public ErrorService(HttpClient httpClient, AuthService authService)
        {
            _httpClient = httpClient;
            _authService = authService;
        }

        /// <summary>
        /// Przesyła nowe zgłoszenie błędu utworzone przez użytkownika na endpoint <c>api/error/submit</c> bez konieczności posiadania aktywnego tokenu JWT.
        /// W przypadku problemów sieciowych lub błędu serwera przechwytuje wyjątek i zwraca czytelny opis przyczyny niepowodzenia.
        /// </summary>
        /// <param name="errorReport">Obiekt <see cref="ErrorReport"/> zawierający opis napotkanego błędu oraz opcjonalny numer telefonu kontaktowego.</param>
        /// <returns>Krotka zawierająca flagę sukcesu (<c>true</c> po przyjęciu zgłoszenia) oraz komunikat błędu (lub <c>null</c> w przypadku powodzenia).</returns>
        public async Task<(bool isSuccess, string ErrorMessage)> SubmitErrorAsync(ErrorReport errorReport)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/error/submit", errorReport);

                if (response.IsSuccessStatusCode)
                {
                    return (true, null); // Sukces - brak danych o błędzie
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, errorContent ?? "Błąd serwera przy przesyłaniu zgłoszenia.");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd podczas zgłaszania błędu: {ex.Message}");
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera z serwera pełną listę wszystkich zgłoszeń błędów przesłanych przez użytkowników na potrzeby widoku administracyjnego.
        /// Żądanie jest autoryzowane tokenem Bearer JWT i kończy się odmową dostępu, jeżeli użytkownik nie jest zalogowany.
        /// </summary>
        /// <returns>Krotka zawierająca status powodzenia, listę obiektów <see cref="ErrorReport"/> (lub <c>null</c> w razie błędu) oraz komunikat diagnostyczny.</returns>
        public async Task<(bool isSuccess, List<ErrorReport> Data, string ErrorMessage)> GetAllErrorsAsync()
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Brak dostępu.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);

                var response = await _httpClient.GetAsync("api/error/all");

                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<ErrorReport>>();
                    return (true, data, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, null, errorContent ?? "Błąd serwera przy pobieraniu zgłoszeń.");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd pobierania zgłoszeń błędów: {ex.Message}");
                return (false, null, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera szczegółowe dane pojedynczego zgłoszenia błędu z endpointu <c>api/error/details/{id}</c> przy użyciu autoryzacji JWT.
        /// Pozwala administratorowi zapoznać się z pełną treścią zgłoszenia, datą utworzenia oraz bieżącym statusem obsługi.
        /// </summary>
        /// <param name="id">Unikalny identyfikator zgłoszenia błędu w bazie danych serwera.</param>
        /// <returns>Krotka ze statusem powodzenia operacji, pobranym obiektem <see cref="ErrorReport"/> oraz ewentualnym komunikatem błędu.</returns>
        public async Task<(bool isSuccess, ErrorReport Data, string ErrorMessage)> GetErrorDetailsAsync(int id)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Brak dostępu.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);

                var response = await _httpClient.GetAsync($"api/error/details/{id}");

                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<ErrorReport>();
                    return (true, data, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, null, errorContent ?? "Błąd serwera przy pobieraniu szczegółów zgłoszenia.");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd podczas pobierania szczegółów zgłoszenia: {ex.Message}");
                return (false, null, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Zmienia status wskazanego zgłoszenia błędu (np. na <c>Nowe</c>, <c>Odebrane</c> lub <c>Zamknięte</c>) za pomocą autoryzowanego żądania PUT.
        /// Umożliwia administratorom śledzenie postępu rozwiązywania problemów zgłaszanych przez użytkowników aplikacji.
        /// </summary>
        /// <param name="id">Identyfikator zgłoszenia błędu, którego status ma zostać zaktualizowany.</param>
        /// <param name="status">Nowa nazwa statusu zgłoszenia przekazywana jako parametr zapytania do API.</param>
        /// <returns>Krotka określająca, czy zmiana statusu powiodła się, wraz z ewentualnym komunikatem błędu zwróconym przez serwer.</returns>
        public async Task<(bool isSuccess, string ErrorMessage)> UpdateErrorStatusAsync(int id, string status)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak dostępu.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);

                var query = $"api/error/update-status/{id}?status={status}";

                var response = await _httpClient.PutAsync(query, null);

                if (response.IsSuccessStatusCode)
                {
                    return (true, null); // Sukces - brak błędów
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, errorContent ?? "Błąd serwera podczas aktualizacji zgłoszenia.");
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd podczas aktualizacji statusu zgłoszenia: {ex.Message}");
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }
    }
}
