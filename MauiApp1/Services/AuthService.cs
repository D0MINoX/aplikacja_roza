using MauiApp1.Models;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;

namespace MauiApp1.Services
{
    /// <summary>
    /// Serwis odpowiedzialny za uwierzytelnianie użytkowników, rejestrację kont, zarządzanie sesją JWT oraz operacje na profilu konta.
    /// Przechowuje aktywny token dostępowy w pamięci podręcznej procesu oraz utrwala go w szyfrowanym magazynie systemowym <see cref="SecureStorage"/>.
    /// </summary>
    public class AuthService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthTokenStore _tokenStore;
        private readonly PushNotificationService _pushNotificationService;
        private const string TokenKey = "jwt_token";

        public string Token
        {
            get => _tokenStore.Token;
            private set => _tokenStore.Token = value;
        }

        /// <summary>
        /// Inicjalizuje serwis uwierzytelniania z przekazaną instancją klienta HTTP oraz współdzielonym magazynem tokenów JWT.
        /// Umożliwia wykonywanie zapytań do endpointów kontrolera <c>api/Auth</c>.
        /// </summary>
        /// <param name="httpClient">Klient HTTP używany do przesyłania żądań logowania, rejestracji i edycji konta.</param>
        /// <param name="tokenStore">Współdzielony magazyn tokenów JWT odczytywany per żądanie przez <see cref="AuthHeaderHandler"/>.</param>
        public AuthService(HttpClient httpClient, AuthTokenStore tokenStore, PushNotificationService pushNotificationService)
        {
            _httpClient = httpClient;
            _tokenStore = tokenStore;
            _pushNotificationService = pushNotificationService;
        }

        /// <summary>
        /// Uwierzytelnia użytkownika na serwerze na podstawie nazwy użytkownika (telefonu/e-maila) oraz hasła.
        /// Po pomyślnej weryfikacji odczytuje token JWT z odpowiedzi API, zapisuje go we właściwości <see cref="Token"/> oraz bezpiecznie utrwala w <see cref="SecureStorage"/>.
        /// </summary>
        /// <param name="username">Login użytkownika (numer telefonu lub adres e-mail) używany do logowania.</param>
        /// <param name="password">Hasło dostępu do konta użytkownika przesyłane do weryfikacji w API.</param>
        /// <returns><c>true</c>, jeżeli logowanie przebiegło pomyślnie i zapisano token JWT; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> LoginAsync(string username, string password)
        {
            var loginData = new { username = username, password = password };
            var response = await _httpClient.PostAsJsonAsync("api/Auth/login", loginData);
            if (response.IsSuccessStatusCode)
            {
                var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
                Token = result.Token;
                await SecureStorage.Default.SetAsync(TokenKey, Token);
                _ = _pushNotificationService.RegisterCurrentDeviceAsync();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Sprawdza podczas uruchamiania aplikacji, czy w bezpiecznym magazynie urządzenia <see cref="SecureStorage"/> znajduje się zapisany i nadal ważny token JWT.
        /// Jeśli token wygasł lub jest uszkodzony, automatycznie czyści sesję lokalną.
        /// </summary>
        /// <returns><c>true</c>, gdy znaleziono niepusty, niewygasły token i przywrócono sesję; <c>false</c>, gdy użytkownik nie jest zalogowany.</returns>
        public async Task<bool> CheckAndSetTokenAsync()
        {
            var token = await SecureStorage.Default.GetAsync(TokenKey);
            if (string.IsNullOrEmpty(token))
            {
                return false;
            }

            try
            {
                var handler = new JwtSecurityTokenHandler();
                var jwt = handler.ReadJwtToken(token);
                if (jwt.ValidTo <= DateTime.UtcNow)
                {
                    await Logout();
                    return false;
                }
            }
            catch
            {
                await Logout();
                return false;
            }

            Token = token;
            _ = _pushNotificationService.RegisterCurrentDeviceAsync();
            return true;
        }

        /// <summary>
        /// Rejestruje nowe konto użytkownika w systemie róż różańcowych poprzez wysłanie danych osobowych i opcjonalnej parafii do endpointu <c>api/Auth/register</c>.
        /// Adres IP do rejestru zgód jest rejestrowany wyłącznie po stronie serwera z połączenia HTTP.
        /// </summary>
        /// <param name="name">Imię nowo rejestrowanego użytkownika.</param>
        /// <param name="surname">Nazwisko nowo rejestrowanego użytkownika.</param>
        /// <param name="username">Adres e-mail pełniący rolę unikalnego identyfikatora logowania.</param>
        /// <param name="password">Hasło wybrane przez użytkownika dla tworzonego konta.</param>
        /// <param name="parish">Opcjonalny identyfikator wybranej parafii lub <c>null</c>, gdy użytkownik nie wybrał żadnej parafii.</param>
        /// <returns><c>true</c>, gdy konto zostało utworzone pomyślnie przez serwer API; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> RegisterAsync(string name, string surname, string username, string password, int? parish)
        {
            var registerData = new
            {
                username = username.Trim(),
                password = password,
                name = name.Trim(),
                surname = surname.Trim(),
                parish = parish
            };

            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/Auth/register", registerData);
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    Debug.WriteLine($"API ERROR: {response.StatusCode} - {errorContent}");
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd rejestracji: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Kończy aktywną sesję zalogowanego użytkownika, czyszcząc token JWT w pamięci aplikacji oraz w <see cref="SecureStorage"/>.
        /// </summary>
        /// <returns><c>true</c>, jeśli wyczyszczenie danych sesji powiodło się; <c>false</c> w przypadku wystąpienia wyjątku dostępu do magazynu.</returns>
        public async Task<bool> Logout()
        {
            try
            {
                await _pushNotificationService.UnregisterCurrentDeviceAsync();
                Token = null;
                SecureStorage.Default.Remove(TokenKey);
                return true;
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        /// <summary>
        /// Sprawdza, czy zalogowany użytkownik posiada uprawnienie do wysyłania powiadomień SMS do członków róży różańcowej.
        /// W pierwszej kolejności weryfikuje lokalnie w oświadczeniach tokenu JWT, czy rola użytkownika nie jest niższa niż zelator, a następnie potwierdza flagę uprawnień w API.
        /// </summary>
        /// <returns><c>true</c>, jeżeli użytkownik jest zalogowany, pełni odpowiednią rolę i serwer potwierdził prawo wysyłki SMS; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> CanUserSendSmsAsync()
        {
            try
            {
                if (string.IsNullOrEmpty(Token))
                {
                    return false;
                }

                var handler = new JwtSecurityTokenHandler();
                var jsonToken = handler.ReadJwtToken(Token);
                var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);

                if (!int.TryParse(roleClaim?.Value, out int parsedRole) || parsedRole > 2)
                {
                    return false;
                }

                var response = await _httpClient.GetAsync("api/Auth/CheckSmsPermission");

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<PermissionResponse>();
                    return result?.canSend ?? false;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Aktualizuje podstawowe dane osobowe użytkownika (imię, nazwisko, e-mail/telefon) oraz opcjonalnie przypisaną parafię na serwerze za pomocą endpointu <c>api/Auth/Edit</c>.
        /// Po pomyślnej zmianie odbiera nowo wygenerowany token JWT zawierający zaktualizowane oświadczenia i nadpisuje go w <see cref="SecureStorage"/>.
        /// </summary>
        /// <param name="userId">Identyfikator edytowanego konta użytkownika.</param>
        /// <param name="name">Nowe imię użytkownika do zapisania w profilu.</param>
        /// <param name="surname">Nowe nazwisko użytkownika do zapisania w profilu.</param>
        /// <param name="email">Nowy adres e-mail lub numer kontaktowy użytkownika.</param>
        /// <param name="parish">Opcjonalny identyfikator wybranej parafii lub <c>null</c> w przypadku braku przypisanej parafii.</param>
        /// <returns><c>true</c>, gdy dane zostały zaktualizowane i odświeżono token JWT; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> UpdateUserAsync(int userId, string name, string surname, string email, int? parish = null)
        {
            var ModifyData = new { id = userId, Name = name, Surname = surname, Email = email, parish = parish };
            try
            {
                if (string.IsNullOrEmpty(Token))
                {
                    return false;
                }

                var response = await _httpClient.PutAsJsonAsync("api/Auth/Edit", ModifyData);
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    Debug.WriteLine($"API ERROR: {response.StatusCode} - {errorContent}");
                    return false;
                }

                var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
                if (!string.IsNullOrEmpty(result?.Token))
                {
                    Token = result.Token;
                    await SecureStorage.Default.SetAsync(TokenKey, Token);
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd Zmiany danych: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Przeprowadza zmianę hasła zalogowanego użytkownika poprzez wysłanie dotychczasowego oraz nowego hasła do endpointu <c>api/Auth/changePassword</c>.
        /// Operacja jest zabezpieczona tokenem Bearer JWT i kończy się niepowodzeniem, jeśli podane stare hasło jest nieprawidłowe.
        /// </summary>
        /// <param name="id">Identyfikator zalogowanego użytkownika zmieniającego hasło.</param>
        /// <param name="oldPassword">Dotychczasowe hasło użytkownika wymagane do potwierdzenia tożsamości.</param>
        /// <param name="newPassword">Nowe hasło, które ma zastąpić obecne hasło w bazie danych.</param>
        /// <returns><c>true</c>, jeżeli serwer zaakceptował i zapisał nowe hasło; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> UpdatePasswordAsync(int id, string oldPassword, string newPassword)
        {
            var ModifyData = new { Id = id, OldPassword = oldPassword, NewPassword = newPassword };
            try
            {
                if (string.IsNullOrEmpty(Token))
                {
                    return false;
                }

                var response = await _httpClient.PutAsJsonAsync("api/Auth/changePassword", ModifyData);
                if (!response.IsSuccessStatusCode)
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    Debug.WriteLine($"API ERROR: {response.StatusCode} - {errorContent}");
                    return false;
                }

                // Zapisz odświeżony token JWT (z nową wartością TokenVersion) zwrócony przez serwer
                var result = await response.Content.ReadFromJsonAsync<LoginResponse>();
                if (!string.IsNullOrEmpty(result?.Token))
                {
                    Token = result.Token;
                    await SecureStorage.Default.SetAsync(TokenKey, Token);
                }

                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Błąd rejestracji: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Trwale usuwa własne konto zalogowanego użytkownika z systemu po zweryfikowaniu podanego hasła przez endpoint <c>api/Auth/delete</c>.
        /// W przypadku powodzenia automatycznie wywołuje metodę <see cref="Logout"/>, usuwając token JWT z pamięci i z <see cref="SecureStorage"/>.
        /// </summary>
        /// <param name="userId">Identyfikator użytkownika żądającego usunięcia swojego konta.</param>
        /// <param name="password">Aktualne hasło użytkownika wymagane przez serwer do autoryzacji operacji usunięcia konta.</param>
        /// <returns><c>true</c>, gdy konto zostało usunięte i sesja lokalna wyczyszczona; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> deleteUser(int userId, string password)
        {
            var Data = new { Id = userId, Password = password };
            try
            {
                if (string.IsNullOrEmpty(Token))
                {
                    return false;
                }

                var request = new HttpRequestMessage(HttpMethod.Delete, "api/Auth/delete")
                {
                    Content = JsonContent.Create(Data)
                };

                var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    return await Logout();
                }
                return false;
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        /// <summary>
        /// Pomocniczy model DTO służący do deserializacji odpowiedzi JSON z endpointu sprawdzającego uprawnienia SMS.
        /// Przechowuje flagę określającą możliwość wysyłania wiadomości tekstowych przez bieżącego użytkownika.
        /// </summary>
        public class PermissionResponse
        {
            public bool canSend { get; set; }
        }
    }
}
