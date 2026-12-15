using System.Diagnostics;
using System.Net.Http.Json;

namespace MauiApp1.Services
{
    /// <summary>
    /// Abstrakcja dostawcy natywnego tokenu push (FCM).
    /// Do czasu dodania plików konfiguracyjnych Firebase (<c>google-services.json</c> / <c>GoogleService-Info.plist</c>)
    /// używana jest domyślna implementacja <see cref="NullPushTokenProvider"/>, dzięki czemu aplikacja działa stabilnie na każdej platformie (w tym iOS przez Sideloadly oraz Windows).
    /// </summary>
    public interface IPushTokenProvider
    {
        Task<string?> GetTokenAsync();
    }

    public sealed class NullPushTokenProvider : IPushTokenProvider
    {
        public Task<string?> GetTokenAsync() => Task.FromResult<string?>(null);
    }

    /// <summary>
    /// Serwis kliencki obsługujący synchronizację tokenu FCM z <c>WebAPI</c> (<c>api/Notifications/register-token</c> i <c>unregister-token</c>)
    /// oraz przekierowanie użytkownika do wiadomości róży po kliknięciu powiadomienia push.
    /// </summary>
    public class PushNotificationService
    {
        private const string CachedTokenKey = "FcmDeviceToken";
        private readonly HttpClient _httpClient;
        private readonly AuthTokenStore _tokenStore;
        private readonly IPushTokenProvider _tokenProvider;
        private int? _pendingRosaryId;

        public PushNotificationService(
            HttpClient httpClient,
            AuthTokenStore tokenStore,
            IPushTokenProvider tokenProvider)
        {
            _httpClient = httpClient;
            _tokenStore = tokenStore;
            _tokenProvider = tokenProvider;
        }

        /// <summary>
        /// Pobiera token FCM z natywnego dostawcy (lub lokalnie zapisanego odświeżonego tokenu) i rejestruje go w API dla zalogowanego użytkownika.
        /// </summary>
        public async Task RegisterCurrentDeviceAsync()
        {
            if (string.IsNullOrWhiteSpace(_tokenStore.Token))
            {
                return;
            }

            try
            {
                string? fcmToken = await _tokenProvider.GetTokenAsync();
                if (string.IsNullOrWhiteSpace(fcmToken))
                {
                    fcmToken = Preferences.Default.Get(CachedTokenKey, string.Empty);
                }

                if (string.IsNullOrWhiteSpace(fcmToken))
                {
                    return;
                }

                await SendRegisterTokenAsync(fcmToken);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"PushNotificationService.RegisterCurrentDeviceAsync error: {ex.Message}");
            }
        }

        /// <summary>
        /// Wywoływane przez natywny callback FCM po otrzymaniu lub odświeżeniu tokenu urządzenia.
        /// Zapisuje token lokalnie i — jeśli użytkownik jest zalogowany — od razu wysyła go do API.
        /// </summary>
        public async Task OnTokenRefreshedAsync(string? newToken)
        {
            if (string.IsNullOrWhiteSpace(newToken))
            {
                return;
            }

            string trimmed = newToken.Trim();
            Preferences.Default.Set(CachedTokenKey, trimmed);

            if (!string.IsNullOrWhiteSpace(_tokenStore.Token))
            {
                await SendRegisterTokenAsync(trimmed);
            }
        }

        /// <summary>
        /// Wyrejestrowuje token FCM z serwera (wywoływane przed wyczyszczeniem tokenu JWT podczas wylogowania).
        /// </summary>
        public async Task UnregisterCurrentDeviceAsync()
        {
            if (string.IsNullOrWhiteSpace(_tokenStore.Token))
            {
                return;
            }

            try
            {
                string token = Preferences.Default.Get(CachedTokenKey, string.Empty);
                if (string.IsNullOrWhiteSpace(token))
                {
                    token = await _tokenProvider.GetTokenAsync() ?? string.Empty;
                }

                if (string.IsNullOrWhiteSpace(token))
                {
                    return;
                }

                await _httpClient.PostAsJsonAsync("api/Notifications/unregister-token", new
                {
                    Token = token,
                    Platform = DeviceInfo.Current.Platform.ToString()
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"PushNotificationService.UnregisterCurrentDeviceAsync error: {ex.Message}");
            }
        }

        /// <summary>
        /// Otwiera stronę wiadomości wskazanej róży po kliknięciu w powiadomienie push.
        /// Jeśli powłoka Shell nie jest jeszcze gotowa, zapamiętuje <paramref name="rosaryId"/> do późniejszego otwarcia przez <see cref="ConsumePendingNavigationAsync"/>.
        /// </summary>
        public async Task HandleRosaryMessageNotificationTapAsync(int rosaryId)
        {
            if (rosaryId <= 0)
            {
                return;
            }

            if (Shell.Current == null)
            {
                _pendingRosaryId = rosaryId;
                return;
            }

            _pendingRosaryId = null;
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                try
                {
                    await Shell.Current.GoToAsync("Messages", new Dictionary<string, object>
                    {
                        { "RosaryId", rosaryId }
                    });
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"HandleRosaryMessageNotificationTapAsync navigation error: {ex.Message}");
                }
            });
        }

        /// <summary>
        /// Realizuje ewentualną oczekującą nawigację z powiadomienia push, które uruchomiło aplikację ze stanu zamkniętego.
        /// </summary>
        public async Task ConsumePendingNavigationAsync()
        {
            if (_pendingRosaryId is int rosaryId && rosaryId > 0 && Shell.Current != null)
            {
                await HandleRosaryMessageNotificationTapAsync(rosaryId);
            }
        }

        private async Task SendRegisterTokenAsync(string fcmToken)
        {
            Preferences.Default.Set(CachedTokenKey, fcmToken);
            var response = await _httpClient.PostAsJsonAsync("api/Notifications/register-token", new
            {
                Token = fcmToken,
                Platform = DeviceInfo.Current.Platform.ToString()
            });

            if (!response.IsSuccessStatusCode)
            {
                Debug.WriteLine($"Push register-token failed: {response.StatusCode}");
            }
        }
    }
}
