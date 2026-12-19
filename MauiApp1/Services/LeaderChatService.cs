using MauiApp1.Models;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;

namespace MauiApp1.Services
{
    /// <summary>
    /// Serwis obsługujący wspólny czat dla administratorów i zelatorów głównych (<c>api/LeaderChat</c>).
    /// </summary>
    public class LeaderChatService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthService _authService;

        public LeaderChatService(HttpClient httpClient, AuthService authService)
        {
            _httpClient = httpClient;
            _authService = authService;
        }

        /// <summary>
        /// Pobiera historię wiadomości czatu (lub wyłącznie nowsze wiadomości po podaniu <paramref name="afterId"/>).
        /// </summary>
        public async Task<(bool IsSuccess, List<LeaderChatMessage> Data, string? ErrorMessage)> GetMessagesAsync(int afterId = 0, int limit = 100)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, new List<LeaderChatMessage>(), "Brak aktywnej sesji użytkownika.");
                }

                string url = afterId > 0
                    ? $"api/LeaderChat/messages?afterId={afterId}&limit={limit}"
                    : $"api/LeaderChat/messages?limit={limit}";

                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var items = await response.Content.ReadFromJsonAsync<List<LeaderChatMessage>>();
                    return (true, items ?? new List<LeaderChatMessage>(), null);
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    return (false, new List<LeaderChatMessage>(), "Czat jest dostępny wyłącznie dla zelatorów głównych i administratorów.");
                }

                string errorContent = await response.Content.ReadAsStringAsync();
                return (false, new List<LeaderChatMessage>(),
                    string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera ({(int)response.StatusCode})." : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"LeaderChatService.GetMessagesAsync error: {ex.Message}");
                return (false, new List<LeaderChatMessage>(), $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Wysyła nową wiadomość na czat zelatorów głównych i administratorów.
        /// </summary>
        public async Task<(bool IsSuccess, LeaderChatMessage? Message, string? ErrorMessage)> SendMessageAsync(string messageBody)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Brak aktywnej sesji użytkownika. Zaloguj się ponownie.");
                }

                var response = await _httpClient.PostAsJsonAsync("api/LeaderChat/send", new
                {
                    MessageBody = messageBody
                });

                if (response.IsSuccessStatusCode)
                {
                    var created = await response.Content.ReadFromJsonAsync<LeaderChatMessage>();
                    return (true, created, null);
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    return (false, null, "Brak uprawnień do pisania na czacie zelatorów.");
                }

                string errorContent = await response.Content.ReadAsStringAsync();
                return (false, null,
                    string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera ({(int)response.StatusCode})." : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"LeaderChatService.SendMessageAsync error: {ex.Message}");
                return (false, null, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Usuwa wskazaną wiadomość z czatu (dozwolone dla autora wiadomości oraz administratora).
        /// </summary>
        public async Task<(bool IsSuccess, string? ErrorMessage)> DeleteMessageAsync(int messageId)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak aktywnej sesji użytkownika.");
                }

                var response = await _httpClient.DeleteAsync($"api/LeaderChat/messages/{messageId}");
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                if (response.StatusCode == HttpStatusCode.Forbidden)
                {
                    return (false, "Brak uprawnień do usunięcia tej wiadomości.");
                }

                string errorContent = await response.Content.ReadAsStringAsync();
                return (false,
                    string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera ({(int)response.StatusCode})." : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"LeaderChatService.DeleteMessageAsync error: {ex.Message}");
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }
    }
}
