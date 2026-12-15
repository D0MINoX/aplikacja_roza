using MauiApp1.Models;
using Newtonsoft.Json.Serialization;
using System;
using System.Collections.Generic;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace MauiApp1.Services
{
    /// <summary>
    /// Serwis obsługujący zapytania do API związane z katalogiem parafii oraz przypisaniem użytkowników do poszczególnych wspólnot parafialnych.
    /// Dostarcza dane wykorzystywane podczas rejestracji konta, wyboru parafii oraz filtrowania dostępnych róż różańcowych.
    /// </summary>
    public class ParishService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthService _authService;

        /// <summary>
        /// Inicjalizuje nową instancję serwisu parafii z klientem HTTP oraz usługą uwierzytelniania.
        /// Umożliwia komunikację z endpointami kontrolera <c>api/Parish</c> na serwerze aplikacji.
        /// </summary>
        /// <param name="httpClient">Klient HTTP skonfigurowany z adresem bazowym serwera API.</param>
        /// <param name="authService">Serwis autoryzacji przechowujący dane bieżącej sesji użytkownika.</param>
        public ParishService(HttpClient httpClient, AuthService authService)
        {
            _httpClient = httpClient;
            _authService = authService;
        }

        /// <summary>
        /// Pobiera z endpointu <c>api/Parish/getAllParish</c> pełną listę wszystkich parafii zarejestrowanych w systemie.
        /// Kolekcja ta służy m.in. do zbudowania listy kafelków w oknie <c>ParishPickerPopup</c> oraz w formularzach administracyjnych.
        /// </summary>
        /// <returns>Krotka zawierająca flagę powodzenia zapytania, listę obiektów <see cref="Parish"/> (lub <c>null</c> przy błędzie) oraz ewentualny komunikat błędu.</returns>
        public async Task<(bool isSuccess, List<Parish> Data, string ErrorMessage)> AllParish()
        {
            string url = $"api/Parish/getAllParish";
            try
            {
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<Parish>>();
                    return (true, data, null);
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (false, null, errorContent ?? $"Błąd serwera: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                return (false, null, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera z serwera szczegółowe informacje o parafii przypisanej do konkretnego konta użytkownika.
        /// Pozwala automatycznie wyświetlić domyślną parafię użytkownika przy przeglądaniu dostępnych róż różańcowych do dołączenia.
        /// </summary>
        /// <param name="UserId">Unikalny identyfikator użytkownika, którego przypisana parafia ma zostać pobrana z API.</param>
        /// <returns>Krotka ze statusem powodzenia operacji, obiektem <see cref="Parish"/> użytkownika oraz opcjonalnym opisem błędu serwera lub połączenia.</returns>
        public async Task<(bool isSuccess, Parish Data, string ErrorMessage)> GetUserParish(int UserId)
        {
            string url = $"api/Parish/getUserParish/{UserId}";
            try
            {
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<Parish>();
                    return (true, data, null);
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (false, null, errorContent ?? $"Błąd serwera: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                return (false, null, $"Błąd połączenia: {ex.Message}");
            }
        }

        public sealed class ParishIntentionsDto
        {
            public int ParishId { get; set; }
            public string ParishName { get; set; } = string.Empty;
            public string Content { get; set; } = string.Empty;
        }

        /// <summary>
        /// Pobiera treść intencji parafialnych (HTML) dla wskazanej parafii z endpointu <c>api/Parish/intentions/{parishId}</c>.
        /// </summary>
        public async Task<(bool isSuccess, ParishIntentionsDto? Data, string? ErrorMessage)> GetParishIntentionsAsync(int parishId)
        {
            string url = $"api/Parish/intentions/{parishId}";
            try
            {
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<ParishIntentionsDto>();
                    return (true, data, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, null, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent);
            }
            catch (Exception ex)
            {
                return (false, null, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Zapisuje treść intencji parafialnych (HTML) dla wskazanej parafii przez endpoint <c>PUT api/Parish/intentions/{parishId}</c>.
        /// </summary>
        public async Task<(bool isSuccess, string? ErrorMessage)> UpdateParishIntentionsAsync(int parishId, string content)
        {
            string url = $"api/Parish/intentions/{parishId}";
            try
            {
                var response = await _httpClient.PutAsJsonAsync(url, new { Content = content ?? string.Empty });
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent);
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        public sealed class PapalIntentionsDto
        {
            public string Content { get; set; } = string.Empty;
        }

        /// <summary>
        /// Pobiera globalną treść intencji papieskich (HTML) z publicznego endpointu <c>GET api/Parish/papal-intentions</c>.
        /// </summary>
        public async Task<(bool isSuccess, string Content, string? ErrorMessage)> GetPapalIntentionsAsync()
        {
            const string url = "api/Parish/papal-intentions";
            try
            {
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<PapalIntentionsDto>();
                    return (true, data?.Content ?? string.Empty, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, string.Empty, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent);
            }
            catch (Exception ex)
            {
                return (false, string.Empty, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Zapisuje globalną treść intencji papieskich (HTML) przez endpoint <c>PUT api/Parish/papal-intentions</c> (tylko administrator).
        /// </summary>
        public async Task<(bool isSuccess, string? ErrorMessage)> UpdatePapalIntentionsAsync(string content)
        {
            const string url = "api/Parish/papal-intentions";
            try
            {
                var response = await _httpClient.PutAsJsonAsync(url, new { Content = content ?? string.Empty });
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent);
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }
    }
}
