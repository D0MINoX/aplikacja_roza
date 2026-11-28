using MauiApp1.Models;
using Newtonsoft.Json.Serialization;
using System.Buffers.Text;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace MauiApp1.Services
{
    /// <summary>
    /// Serwis udostępniający operacje administracyjne dla administratorów systemu, głównych zelatorów oraz zelatorów róż różańcowych.
    /// Zapewnia komunikację z chronionymi endpointami API (autoryzacja Bearer JWT) w zakresie weryfikacji członków, zarządzania różami i parafiami, edycji rozważań, ról, zgód RODO oraz zewnętrznych numerów SMS.
    /// </summary>
    public class AdminService
    {
        private readonly HttpClient _httpClient;
        private readonly AuthService _authService;

        /// <summary>
        /// Inicjalizuje nową instancję serwisu administracyjnego z wstrzykniętym klientem HTTP oraz usługą uwierzytelniania.
        /// Wykorzystuje <see cref="AuthService"/> do pobierania aktywnego tokenu JWT dołączanego do nagłówków żądań administracyjnych.
        /// </summary>
        /// <param name="httpClient">Klient HTTP skonfigurowany z adresem bazowym serwera API aplikacji różańcowej.</param>
        /// <param name="authService">Serwis autoryzacji przechowujący token JWT aktualnie zalogowanego użytkownika.</param>
        public AdminService(HttpClient httpClient, AuthService authService)
        {
            _httpClient = httpClient;
            _authService = authService;
        }

        /// <summary>
        /// Pobiera z serwera listę użytkowników przypisanych do wskazanej róży różańcowej wraz z ich statusem autoryzacji i danymi kontaktowymi.
        /// Żądanie wymaga ważnego tokenu JWT w nagłówku <c>Authorization</c> i jest wykorzystywane w widokach zarządzania składem róży oraz weryfikacji członków.
        /// </summary>
        /// <param name="rosaryId">Identyfikator róży różańcowej, której lista członków ma zostać pobrana z API.</param>
        /// <returns>Krotka zawierająca flagę powodzenia operacji, listę modeli <see cref="AdminUserView"/> (lub <c>null</c> w razie błędu) oraz ewentualny komunikat błędu.</returns>
        public async Task<(bool isSuccess, List<AdminUserView> Data, string ErrorMessage)> AdminUsers(int rosaryId)
        {
            string url = $"api/Admin/{rosaryId}/usersShow";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Błąd dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<AdminUserView>>();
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
        /// Zatwierdza oczekujące zgłoszenie użytkownika do wybranej róży różańcowej poprzez wywołanie autoryzowanego żądania PUT w API.
        /// Po pomyślnej weryfikacji członek uzyskuje pełny dostęp do grupy modlitewnej oraz jej ogłoszeń wewnątrz aplikacji.
        /// </summary>
        /// <param name="userId">Identyfikator użytkownika oczekującego na zatwierdzenie członkostwa w róży.</param>
        /// <param name="rosaryId">Identyfikator róży różańcowej, w której członkostwo użytkownika jest autoryzowane.</param>
        /// <returns>Krotka określająca, czy zatwierdzenie się powiodło (<c>isSuccess</c>), oraz zwracająca komunikat odpowiedzi serwera lub opis błędu.</returns>
        public async Task<(bool isSuccess, string ErrorMessage)> VerifyUser(int userId, int rosaryId)
        {
            string url = $"api/Admin/{userId}/Authorization/{rosaryId}";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Błąd dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.PutAsync(url, null);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    return (true, content);
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (false, errorContent ?? $"Błąd serwera: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Usuwa członkostwo wskazanego użytkownika z danej róży różańcowej za pomocą autoryzowanego żądania DELETE do API.
        /// Operacja wypisuje użytkownika z grupy modlitewnej (lub odrzuca jego prośbę o dołączenie) bez usuwania samego konta z systemu.
        /// </summary>
        /// <param name="userId">Identyfikator użytkownika, którego powiązanie z różą różańcową ma zostać usunięte.</param>
        /// <param name="rosaryId">Identyfikator róży różańcowej, z której użytkownik zostaje usunięty.</param>
        /// <returns>Krotka zawierająca informację o powodzeniu operacji oraz treść odpowiedzi serwera lub komunikat błędu.</returns>
        public async Task<(bool isSuccess, string ErrorMessage)> DeleteUser(int userId, int rosaryId)
        {
            string url = $"api/Admin/delete-membership/{userId}/{rosaryId}";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Błąd dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.DeleteAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    return (true, content);
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (false, errorContent ?? $"Błąd serwera: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera z serwera listę użytkowników posiadających uprawnienia zelatora, którzy mogą zostać przypisani jako opiekunowie nowej róży różańcowej.
        /// Wymaga aktywnej sesji JWT i służy do wypełnienia listy wyboru zelatora w formularzu tworzenia róży.
        /// </summary>
        /// <returns>Krotka zawierająca flagę sukcesu, kolekcję obiektów <see cref="AdminUserView"/> reprezentujących zelatorów oraz opcjonalny komunikat błędu.</returns>
        public async Task<(bool isSuccess, List<AdminUserView> Data, string ErrorMessage)> AdminZelators()
        {
            string url = $"api/Admin/zelatorsShow";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Błąd dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<AdminUserView>>();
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
        /// Rejestruje w systemie nową różę różańcową powiązaną z wybraną parafią oraz wskazanym zelatorem prowadzącym grupę.
        /// Wysyła dane w formacie JSON z tokenem Bearer JWT do endpointu <c>api/Admin/AddRosary</c> i loguje szczegóły ewentualnego błędu w konsoli diagnostycznej.
        /// </summary>
        /// <param name="name">Nazwa nowo tworzonej róży różańcowej wyświetlana użytkownikom na listach grup.</param>
        /// <param name="parish">Identyfikator parafii, do której ma zostać przypisana tworzona róża różańcowa.</param>
        /// <param name="zelatorId">Identyfikator użytkownika pełniącego funkcję zelatora odpowiedzialnego za różę.</param>
        /// <returns><c>true</c>, jeśli róża została pomyślnie utworzona na serwerze; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> RegisterAsync(string name, int parish, int zelatorId)
        {
            var registerData = new { name = name, parish = parish, zelatorsId = zelatorId };
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return false;
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.PostAsJsonAsync("api/Admin/AddRosary", registerData);
                if (!response.IsSuccessStatusCode)
                {
                    // ODCZYTAJ TREŚĆ BŁĘDU Z API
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
        /// Aktualizuje w bazie danych treść rozważania różańcowego oraz opcjonalny odnośnik zewnętrzny dla wybranej tajemnicy i dnia cyklu 30-dniowego.
        /// Przesyła zmodyfikowane dane żądaniem PUT do endpointu administracyjnego <c>api/Admin/ModifyMeditation</c> przy użyciu autoryzacji JWT.
        /// </summary>
        /// <param name="Title">Pełna nazwa tajemnicy różańcowej, której dotyczy modyfikowane rozważanie.</param>
        /// <param name="Content">Nowa treść tekstu rozważania przeznaczona do wyświetlenia dla wskazanego dnia.</param>
        /// <param name="Date">Numer dnia w cyklu miesięcznym (od 0 dla wstępu do 31), dla którego zapisywane jest rozważanie.</param>
        /// <param name="link">Opcjonalny adres URL do zewnętrznego materiału lub nagrania powiązanego z rozważaniem.</param>
        /// <returns><c>true</c>, gdy zmiana rozważania została zaakceptowana przez serwer API; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> ModifyMeditationAsync(string Title, string Content, int Date, string link)
        {
            var ModifyData = new { Title = Title, Content = Content, Date = Date, Link = link };
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return false;
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.PutAsJsonAsync("api/Admin/ModifyMeditation", ModifyData);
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
                Debug.WriteLine($"Błąd Zmiany rozważania: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Pobiera listę użytkowników podlegających zarządzaniu uprawnieniami z perspektywy określonej roli zalogowanego administratora lub głównego zelatora.
        /// Pozwala widokowi zmiany uprawnień wyświetlić aktualne role systemowe użytkowników oraz ich dostęp do funkcji wysyłki SMS.
        /// </summary>
        /// <param name="UserRole">Numer roli zalogowanego zarządcy determinujący zakres zwracanych kont użytkowników przez API.</param>
        /// <returns>Krotka zawierająca status powodzenia zapytania, listę obiektów <see cref="AdminUserView"/> oraz ewentualny komunikat błędu.</returns>
        public async Task<(bool isSuccess, List<AdminUserView> Data, string ErrorMessage)> UsersPrivilagiesShow(int UserRole)
        {
            string url = $"api/Admin/usersShow/{UserRole}";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, $"Błąd serwera: odmowa dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<AdminUserView>>();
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
        /// Pobiera z API wykaz użytkowników posiadających rolę głównego zelatora, którzy mogą zarządzać parafiami i podległymi różami.
        /// Wykorzystywana m.in. w formularzu dodawania nowej parafii do wyboru opiekuna parafialnego przy autoryzacji tokenem JWT.
        /// </summary>
        /// <returns>Krotka ze statusem powodzenia operacji, listą modeli <see cref="AdminUserView"/> głównych zelatorów oraz ewentualnym komunikatem błędu.</returns>
        public async Task<(bool isSuccess, List<AdminUserView> Data, string ErrorMessage)> AdminMainZelators()
        {
            string url = $"api/Admin/MainZelatorsShow";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, $"Błąd serwera: odmowa dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<AdminUserView>>();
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
        /// Tworzy w bazie danych nową parafię i przypisuje do niej wybranego głównego zelatora za pośrednictwem endpointu <c>api/Admin/AddParish</c>.
        /// Operacja wymaga uprawnień administratora potwierdzonych tokenem JWT i udostępnia utworzoną parafię w oknach wyboru podczas rejestracji róż i kont.
        /// </summary>
        /// <param name="name">Pełna nazwa dodawanej parafii prezentowana użytkownikom aplikacji.</param>
        /// <param name="zelatorId">Identyfikator użytkownika wyznaczonego na głównego zelatora tej parafii.</param>
        /// <returns><c>true</c>, gdy parafia została pomyślnie dodana na serwerze; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> AddParish(string name, int zelatorId)
        {
            var registerData = new { name = name, zelatorsId = zelatorId };
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return false;
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.PostAsJsonAsync("api/Admin/AddParish", registerData);
                if (!response.IsSuccessStatusCode)
                {
                    // ODCZYTAJ TREŚĆ BŁĘDU Z API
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
        /// Zapisuje na serwerze zmienioną rolę systemową wskazanego użytkownika oraz jego uprawnienie do rozsyłania wiadomości SMS do członków róż.
        /// Wysyła żądanie PUT z tokenem Bearer JWT do endpointu <c>api/Admin/UpdatePermissions</c> z widoku zarządzania uprawnieniami.
        /// </summary>
        /// <param name="userId">Unikalny identyfikator użytkownika, którego uprawnienia są aktualizowane.</param>
        /// <param name="userRole">Nowy identyfikator roli systemowej (np. Admin, Zelator główny, Zelator, Członek róży).</param>
        /// <param name="userCanSendSMS">Flaga określająca, czy użytkownik może wysyłać powiadomienia SMS w ramach róży.</param>
        /// <returns><c>true</c>, jeśli aktualizacja uprawnień zakończyła się powodzeniem; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> UpdateUserPermissions(int userId, int userRole, bool userCanSendSMS)
        {
            var ModifyData = new { Id = userId, Role = userRole, CanSendSMS = userCanSendSMS };
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return false;
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.PutAsJsonAsync("api/Admin/UpdatePermissions", ModifyData);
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
                Debug.WriteLine($"Błąd Zmiany uprawnień: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Pobiera z serwera rejestr zgód użytkowników (m.in. zgód na przetwarzanie danych i kontakt SMS wraz ze znacznikiem czasu oraz adresem IP).
        /// Wymaga aktywnej sesji JWT administratora i prezentuje dane w module audytu zgód.
        /// </summary>
        /// <returns>Krotka zawierająca flagę sukcesu, listę obiektów <see cref="UserConsent"/> oraz opcjonalny komunikat błędu w razie niepowodzenia.</returns>
        public async Task<(bool isSuccess, List<UserConsent> Data, string ErrorMessage)> AdminConsentsShow()
        {
            string url = $"api/Admin/ConsentsShow";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Błąd dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync(url);
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<UserConsent>>();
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
        /// Usuwa zewnętrzny numer telefonu członka niekorzystającego z aplikacji z wybranej róży różańcowej.
        /// Po wykonaniu autoryzowanego żądania DELETE numer ten nie będzie już uwzględniany przy masowej wysyłce ogłoszeń SMS w tej róży.
        /// </summary>
        /// <param name="userId">Identyfikator wpisu zewnętrznego numeru telefonu przeznaczonego do usunięcia.</param>
        /// <param name="rosaryId">Identyfikator róży różańcowej, do której przypisany był usuwany numer zewnętrzny.</param>
        /// <returns>Krotka ze statusem powodzenia operacji oraz komunikatem zwrotnym z serwera lub opisem błędu.</returns>
        public async Task<(bool isSuccess, string ErrorMessage)> DeleteExternalNumber(int userId, int rosaryId)
        {
            string url = $"api/Admin/deleteExternalNumber/{userId}/{rosaryId}";
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, $"Błąd serwera: odmowa dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.DeleteAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    return (true, content);
                }
                else
                {
                    var errorContent = await response.Content.ReadAsStringAsync();
                    return (false, errorContent ?? $"Błąd serwera: {response.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Rejestruje w wybranej róży różańcowej nowego członka zewnętrznego (osobę bez konta w aplikacji odbierającą komunikaty przez SMS).
        /// Przesyła do API dane kontaktowe wraz z publicznym adresem IP urządzenia w celu odnotowania zgody na przetwarzanie numeru telefonu.
        /// </summary>
        /// <param name="name">Opcjonalne imię członka zewnętrznego dodawanego do listy kontaktowej róży.</param>
        /// <param name="surname">Opcjonalne nazwisko członka zewnętrznego ułatwiające identyfikację na liście.</param>
        /// <param name="phone">Numer telefonu komórkowego przeznaczony do odbierania wiadomości SMS z róży.</param>
        /// <param name="rosaryId">Identyfikator róży różańcowej, do której przypisywany jest zewnętrzny członek.</param>
        /// <param name="publicIp">Publiczny adres IP urządzenia rejestrującego, zapisywany w rejestrze zgód.</param>
        /// <returns><c>true</c>, gdy serwer API potwierdził dodanie numeru zewnętrznego kodem sukcesu HTTP; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> RegisterExternalMemberAsync(string? name, string? surname, string phone, int rosaryId, string publicIp)
        {
            var request = new
            {
                FirstName = name,
                LastName = surname,
                PhoneNumber = phone,
                RosaryId = rosaryId,
                UserIp = publicIp
            };

            if (string.IsNullOrEmpty(_authService.Token))
            {
                return false;
            }

            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
            var response = await _httpClient.PostAsJsonAsync($"api/Admin/AddExternalMember", request);
            return response.IsSuccessStatusCode;
        }

        /// <summary>
        /// Aktualizuje imię, nazwisko oraz numer telefonu istniejącego członka zewnętrznego w bazie danych poprzez endpoint <c>api/Admin/UpdateExternalMember</c>.
        /// Wykorzystuje token JWT zalogowanego zelatora lub administratora do autoryzacji edycji danych kontaktowych SMS.
        /// </summary>
        /// <param name="userId">Identyfikator rekordu członka zewnętrznego podlegającego modyfikacji.</param>
        /// <param name="name">Zaktualizowane imię przypisane do zewnętrznego numeru telefonu (opcjonalne).</param>
        /// <param name="surname">Zaktualizowane nazwisko przypisane do zewnętrznego numeru telefonu (opcjonalne).</param>
        /// <param name="phoneNumber">Nowy lub skorygowany numer telefonu członka zewnętrznego.</param>
        /// <returns><c>true</c>, jeśli zmiany zostały pomyślnie zapisane na serwerze; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> UpdateExternalMember(int userId, string? name, string? surname, string phoneNumber)
        {
            var ModifyData = new { Id = userId, Name = name, Surname = surname, PhoneNumber = phoneNumber };
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return false;
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.PutAsJsonAsync("api/Admin/UpdateExternalMember", ModifyData);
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
                Debug.WriteLine($"Błąd Zmiany uprawnień: {ex.Message}");
                return false;
            }
        }

        /// <summary>
        /// Trwale usuwa konto wskazanego użytkownika z bazy danych systemu na żądanie uprawnionego administratora.
        /// Wysyła żądanie HTTP DELETE z identyfikatorem użytkownika w treści JSON do endpointu <c>api/Admin/deleteUser</c>.
        /// </summary>
        /// <param name="userId">Identyfikator konta użytkownika przeznaczonego do całkowitego usunięcia z systemu.</param>
        /// <returns>Krotka zawierająca flagę powodzenia usunięcia konta oraz ewentualny komunikat błędu zwrócony przez serwer lub warstwę sieciową.</returns>
        public async Task<(bool isSuccess, string ErrorMessage)> deleteUser(int userId)
        {
            var Data = new { Id = userId };
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak dostępu");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var request = new HttpRequestMessage(HttpMethod.Delete, "api/Admin/deleteUser")
                {
                    Content = JsonContent.Create(Data)
                };

                var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, errorContent ?? $"Błąd serwera: {response.StatusCode}");
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera z serwera raport obecności plików audio MP3 dla wszystkich 32 dni (0–31) wskazanej tajemnicy różańcowej.
        /// Wymaga aktywnego tokenu JWT administratora (rola 0) i jest wykorzystywany w panelu zarządzania nagraniami audio.
        /// </summary>
        /// <param name="mysteryTitle">Pełna nazwa tajemnicy różańcowej, dla której sprawdzane są nagrania na serwerze.</param>
        /// <returns>Krotka ze statusem powodzenia, raportem <see cref="MeditationAudioMysteryStatus"/> oraz ewentualnym komunikatem błędu.</returns>
        public async Task<(bool isSuccess, MeditationAudioMysteryStatus? Data, string? ErrorMessage)> GetMysteryAudioStatusAsync(string mysteryTitle)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Brak aktywnej sesji administratora.");
                }

                string url = $"api/Meditations/audio/status?title={Uri.EscapeDataString(mysteryTitle.Trim())}";
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync(url);

                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<MeditationAudioMysteryStatus>();
                    return (true, data, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                string cleaned = string.IsNullOrWhiteSpace(errorContent)
                    ? $"Błąd serwera: {response.StatusCode}"
                    : errorContent.Trim().Trim('"');
                return (false, null, cleaned);
            }
            catch (Exception ex)
            {
                return (false, null, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Przesyła wybrany przez administratora plik MP3 na serwer (endpoint <c>api/Meditations/audio/upload</c>) jako formularz <c>multipart/form-data</c>,
        /// zapisując lub podmieniając nagranie dla wskazanej tajemnicy różańcowej i numeru dnia (0–31).
        /// </summary>
        /// <param name="mysteryTitle">Pełna nazwa tajemnicy różańcowej.</param>
        /// <param name="day">Numer dnia cyklu (0 = Wprowadzenie, 1–30 = dni miesiąca, 31 = Dodatek).</param>
        /// <param name="fileStream">Otwarty strumień danych binarnych przesyłanego pliku MP3.</param>
        /// <param name="fileName">Nazwa przesyłanego pliku z rozszerzeniem <c>.mp3</c>.</param>
        /// <returns>Krotka ze statusem powodzenia operacji oraz ewentualnym komunikatem błędu zwróconym przez API lub warstwę sieciową.</returns>
        public async Task<(bool isSuccess, string? ErrorMessage)> UploadMeditationAudioAsync(
            string mysteryTitle,
            int day,
            Stream fileStream,
            string fileName)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak aktywnej sesji administratora.");
                }

                using var content = new MultipartFormDataContent();
                content.Add(new StringContent(mysteryTitle.Trim()), "title");
                content.Add(new StringContent(day.ToString()), "date");

                var streamContent = new StreamContent(fileStream);
                streamContent.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
                content.Add(streamContent, "file", string.IsNullOrWhiteSpace(fileName) ? $"dzien_{day:D2}.mp3" : fileName);

                using var request = new HttpRequestMessage(HttpMethod.Post, "api/Meditations/audio/upload")
                {
                    Content = content
                };
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);

                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
                var response = await _httpClient.SendAsync(request, cts.Token);

                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                string cleaned = string.IsNullOrWhiteSpace(errorContent)
                    ? $"Błąd serwera ({(int)response.StatusCode})."
                    : errorContent.Trim().Trim('"');
                return (false, cleaned);
            }
            catch (TaskCanceledException)
            {
                return (false, "Przekroczono limit czasu wysyłania pliku audio.");
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera szczegółowe metadane pojedynczej róży różańcowej (nazwę, parafię, bieżącego zelatora oraz liczbę członków) z endpointu <c>api/Admin/rosary/{rosaryId}/details</c>.
        /// </summary>
        /// <param name="rosaryId">Identyfikator róży różańcowej.</param>
        /// <returns>Krotka ze statusem powodzenia, modelem <see cref="AdminRosaryDetails"/> oraz ewentualnym opisem błędu.</returns>
        public async Task<(bool isSuccess, AdminRosaryDetails? Data, string? ErrorMessage)> GetRosaryDetailsAsync(int rosaryId)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Brak aktywnej sesji.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync($"api/Admin/rosary/{rosaryId}/details");
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<AdminRosaryDetails>();
                    return (true, data, null);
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
        /// Aktualizuje nazwę istniejącej róży różańcowej oraz opcjonalnie zmienia przypisanego do niej zelatora poprzez endpoint <c>api/Admin/UpdateRosary/{rosaryId}</c>.
        /// </summary>
        /// <param name="rosaryId">Identyfikator modyfikowanej róży różańcowej.</param>
        /// <param name="name">Nowa nazwa róży różańcowej.</param>
        /// <param name="zelatorId">Opcjonalny identyfikator nowego zelatora róży lub <c>null</c>, gdy zelator pozostaje bez zmian.</param>
        /// <returns>Krotka ze statusem powodzenia oraz ewentualnym komunikatem błędu zwróconym przez API.</returns>
        public async Task<(bool isSuccess, string? ErrorMessage)> UpdateRosaryAsync(int rosaryId, string name, int? zelatorId)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak aktywnej sesji.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var payload = new { Name = name, ZelatorId = zelatorId };
                var response = await _httpClient.PutAsJsonAsync($"api/Admin/UpdateRosary/{rosaryId}", payload);
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Trwale usuwa wskazaną różę różańcową wraz z jej powiązaniami i wiadomościami poprzez endpoint <c>api/Admin/DeleteRosary/{rosaryId}</c>.
        /// </summary>
        /// <param name="rosaryId">Identyfikator róży przeznaczonej do usunięcia.</param>
        /// <returns>Krotka ze statusem powodzenia oraz ewentualnym komunikatem błędu.</returns>
        public async Task<(bool isSuccess, string? ErrorMessage)> DeleteRosaryAsync(int rosaryId)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak aktywnej sesji.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.DeleteAsync($"api/Admin/DeleteRosary/{rosaryId}");
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Pobiera szczegółowy wykaz wszystkich parafii wraz z liczbą przypisanych róż i głównym zelatorem z endpointu <c>api/Admin/ParishesDetails</c>.
        /// </summary>
        /// <returns>Krotka ze statusem powodzenia, listą modeli <see cref="AdminParishDetails"/> oraz ewentualnym opisem błędu.</returns>
        public async Task<(bool isSuccess, List<AdminParishDetails>? Data, string? ErrorMessage)> GetParishesDetailsAsync()
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, null, "Brak aktywnej sesji.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.GetAsync("api/Admin/ParishesDetails");
                if (response.IsSuccessStatusCode)
                {
                    var data = await response.Content.ReadFromJsonAsync<List<AdminParishDetails>>();
                    return (true, data ?? new List<AdminParishDetails>(), null);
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
        /// Aktualizuje nazwę istniejącej parafii oraz opcjonalnie zmienia jej głównego zelatora poprzez endpoint <c>api/Admin/UpdateParish/{parishId}</c>.
        /// </summary>
        /// <param name="parishId">Identyfikator edytowanej parafii.</param>
        /// <param name="name">Nowa nazwa parafii.</param>
        /// <param name="zelatorId">Identyfikator nowego głównego zelatora, <c>0</c> dla odpięcia obecnego albo <c>null</c> dla zachowania obecnego przypisania.</param>
        /// <returns>Krotka ze statusem powodzenia oraz ewentualnym opisem błędu.</returns>
        public async Task<(bool isSuccess, string? ErrorMessage)> UpdateParishAsync(int parishId, string name, int? zelatorId)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak aktywnej sesji.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var payload = new { Name = name, ZelatorId = zelatorId };
                var response = await _httpClient.PutAsJsonAsync($"api/Admin/UpdateParish/{parishId}", payload);
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }

        /// <summary>
        /// Usuwa wskazaną parafię z bazy danych poprzez endpoint <c>api/Admin/DeleteParish/{parishId}</c>, o ile nie zawiera ona żadnych róż różańcowych.
        /// </summary>
        /// <param name="parishId">Identyfikator parafii przeznaczonej do usunięcia.</param>
        /// <returns>Krotka ze statusem powodzenia oraz ewentualnym komunikatem błędu zwróconym przez serwer.</returns>
        public async Task<(bool isSuccess, string? ErrorMessage)> DeleteParishAsync(int parishId)
        {
            try
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return (false, "Brak aktywnej sesji.");
                }

                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _authService.Token);
                var response = await _httpClient.DeleteAsync($"api/Admin/DeleteParish/{parishId}");
                if (response.IsSuccessStatusCode)
                {
                    return (true, null);
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                return (false, string.IsNullOrWhiteSpace(errorContent) ? $"Błąd serwera: {response.StatusCode}" : errorContent.Trim().Trim('"'));
            }
            catch (Exception ex)
            {
                return (false, $"Błąd połączenia: {ex.Message}");
            }
        }
    }
}
