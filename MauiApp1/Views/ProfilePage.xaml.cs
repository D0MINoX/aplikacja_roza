using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Core;
using CommunityToolkit.Maui.Extensions;
using MauiApp1.Components;
using MauiApp1.Models;
using MauiApp1.Services;
using Microsoft.Maui.Controls.Shapes;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1;

/// <summary>
/// Strona profilu zalogowanego użytkownika prezentująca jego imię, nazwisko, rolę, przypisaną parafię oraz przynależność do róży różańcowej.
/// Umożliwia edycję danych osobowych i zmianę hasła za pomocą okien modalnych, dołączenie do róży, przejście do panelu administracyjnego, wylogowanie oraz trwałe usunięcie konta.
/// </summary>
public partial class ProfilePage : ContentPage
{
    private readonly AuthService _authService;
    private readonly RosaryService _rosaryService;
    private readonly ParishService _parishService;
    private bool isParish = false;
    private bool _isEditingUser = false;
    private int UserId { get; set; }
    private string UserName { get; set; }
    private string UserSurname { get; set; }
    private string UserEmail { get; set; }
    private int UserRole { get; set; }
    private int Parish { get; set; }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ProfilePage"/> oraz ładuje elementy interfejsu z pliku XAML.
    /// Zapisuje referencje do serwisów aplikacyjnych i wstępnie dekoduje token JWT zalogowanego użytkownika.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania obsługujący token JWT, edycję profilu, zmianę hasła oraz wylogowanie.</param>
    /// <param name="parishService">Serwis służący do pobrania informacji o parafii przypisanej do użytkownika.</param>
    /// <param name="rosaryService">Serwis pobierający listę róż różańcowych, do których należy użytkownik.</param>
    public ProfilePage(AuthService authService, ParishService parishService, RosaryService rosaryService)
    {
        InitializeComponent();
        _authService = authService;
        _rosaryService = rosaryService;
        _parishService = parishService;
        DecodeToken(_authService.Token);

        // RosariesShow();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony profilu na ekranie.
    /// Upewnia się, że dane z tokenu zostały odczytane, pobiera z serwera nazwę i identyfikator parafii użytkownika oraz odświeża informację o przynależności do róży.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (UserId == 0)
        {
            DecodeToken(_authService.Token);
        }

        if (UserId > 0)
        {
            await RefreshUserParishAsync();
            RosariesShow();
        }
    }

    /// <summary>
    /// Pobiera z serwera informację o aktualnie przypisanej parafii zalogowanego użytkownika i aktualizuje stan oraz etykietę <c>ParishLabel</c>.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące odświeżenie danych parafii użytkownika.</returns>
    private async Task RefreshUserParishAsync()
    {
        if (UserId <= 0)
        {
            return;
        }

        var response = await _parishService.GetUserParish(UserId);
        if (response.isSuccess && response.Data is not null)
        {
            ParishLabel.Text = response.Data.Name;
            Parish = response.Data.Id;
            isParish = Parish > 0;
        }
        else
        {
            ParishLabel.Text = response.ErrorMessage ?? "Nie udało się pobrać parafii";
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku wylogowania z konta użytkownika.
    /// Czyści sesję w <see cref="AuthService"/>, wyświetla komunikat o wyniku operacji i przekierowuje nawigację na ekran główny <c>//Home</c>.
    /// </summary>
    /// <param name="sender">Przycisk wylogowania wywołujący zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Logout_Clicked(object sender, EventArgs e)
    {
        bool IsLoggedout = await _authService.Logout();
        if (IsLoggedout)
        {
            await DisplayAlertAsync("Informacja", "Konto zostało pomyślnie wylogowane", "OK");
        }
        else
        {
            await DisplayAlertAsync("BŁĄD", "Wylogowanie nie powiodło się, spróbuj ponownie", "OK");
        }

        await Shell.Current.GoToAsync("//Home");
    }

    /// <summary>
    /// Dekoduje przekazany token JWT i wyodrębnia z jego oświadczeń identyfikator, imię, nazwisko, adres e-mail oraz rolę użytkownika.
    /// Aktualizuje etykiety powitalne w widoku profilu i uwidacznia przycisk przejścia do panelu administracyjnego dla wszystkich ról uprawnionych (0 – Administrator, 1 – Główny Zelator, 2 – Zelator) na każdej platformie.
    /// </summary>
    /// <param name="token">Ciąg znaków reprezentujący podpisany token JWT sesji użytkownika.</param>
    /// <returns>Zadanie asynchroniczne reprezentujące operację odczytu tokenu i aktualizacji kontrolek profilu.</returns>
    public async Task DecodeToken(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(token);

        var nameClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "unique_name" || c.Type == ClaimTypes.Name);
        string username = nameClaim?.Value ?? "Brak Imienia";

        var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        var emailClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "email" || c.Type == ClaimTypes.Email);
        UserEmail = emailClaim?.Value ?? "Brak adresu Email";
        var IdClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
        if (int.TryParse(IdClaim?.Value, out int id))
        {
            this.UserId = id;
        }

        List<string> roles = ["Rola: Administrator", "Rola: Główny Zelator", "Zelator:", "Członek róży:"];

        Name.Text = "Witaj " + username;
        var names = username.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        UserName = names.ElementAtOrDefault(0) ?? string.Empty;
        UserSurname = names.ElementAtOrDefault(1) ?? string.Empty;
        UserRole = int.TryParse(roleClaim?.Value, out int role) ? role : 4;
        Role.Text = UserRole >= 0 && UserRole < roles.Count ? roles[UserRole] : "Brak roli";
        adminBtn.IsVisible = UserRole is 0 or 1 or 2;
    }

    /// <summary>
    /// Pobiera z serwera listę zatwierdzonych oraz oczekujących róż różańcowych przypisanych do bieżącego użytkownika.
    /// W wątku głównym aktualizuje etykietę <c>Role</c> o nazwę róży lub status oczekiwania na akceptację zelatora oraz steruje widocznością sekcji dołączania <c>RosariesContainer</c>.
    /// </summary>
    private async void RosariesShow()
    {
        if (UserRole == 0)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                Role.Text = "Rola: Administrator";
                RosariesContainer.IsVisible = false;
            });
            return;
        }

        List<RosaryInfo> rosaryInfos = await _rosaryService.GetUserRosariesAsync(UserId);
        List<RosaryInfo> pendingRosaries = rosaryInfos == null || rosaryInfos.Count == 0
            ? await _rosaryService.GetPendingUserRosariesAsync(UserId)
            : new List<RosaryInfo>();

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (rosaryInfos == null || rosaryInfos.Count == 0)
            {
                if (pendingRosaries != null && pendingRosaries.Count > 0)
                {
                    string pendingNames = string.Join(", ", pendingRosaries.Select(r => r.Name));
                    Role.Text = $"Oczekuje na akceptację Zelatora: {pendingNames}";
                }
                else
                {
                    Role.Text = UserRole == 1
                        ? "Rola: Główny Zelator"
                        : "Nie należysz do żadnej róży";
                }

                RosariesContainer.IsVisible = true;
            }
            else
            {
                if (UserRole == 1)
                {
                    string rosaryNames = string.Join(", ", rosaryInfos.Select(r => r.Name));
                    Role.Text = $"Rola: Główny Zelator • {rosaryNames}";
                }
                else
                {
                    List<string> roles = ["Rola: Administrator", "Rola: Główny Zelator", "Zelator:", "Członek róży:"];
                    string rolePrefix = UserRole >= 0 && UserRole < roles.Count ? roles[UserRole] : "Róża:";
                    Role.Text = $"{rolePrefix} {rosaryInfos[0].Name}";
                }

                RosariesContainer.IsVisible = false;
            }
        });
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku dołączenia do róży różańcowej w widoku profilu.
    /// Jeśli użytkownik ma już przypisaną parafię, otwiera bezpośrednio listę róż (<c>JoinRosary</c>), a w przeciwnym wypadku kieruje najpierw do wyboru parafii (<c>SelectParish</c>).
    /// </summary>
    /// <param name="sender">Przycisk dołączania do róży wywołujący zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void JoinBtn_Clicked(object sender, EventArgs e)
    {
        if (isParish)
        {
            var navigationParameter = new Dictionary<string, object> { { "UserId", UserId }, { "Parish", Parish } };
            await Shell.Current.GoToAsync("JoinRosary", navigationParameter);
        }
        else
        {
            var navigationParameter = new Dictionary<string, object> { { "UserId", UserId } };
            await Shell.Current.GoToAsync("SelectParish", navigationParameter);
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku otwierającego panel administracyjny.
    /// Przekierowuje uprawnionego użytkownika (administratora lub zelatora) za pomocą nawigacji Shell do trasy <c>AdminPage</c>.
    /// </summary>
    /// <param name="sender">Przycisk panelu administracyjnego wywołujący zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void AdminBtn_Clicked(object sender, EventArgs e)
    {
        Shell.Current.GoToAsync("AdminPage");
    }

    /// <summary>
    /// Obsługuje dotknięcie opcji edycji podstawowych danych konta użytkownika.
    /// Pobiera listę parafii, wyświetla okno modalne <see cref="EditUserPopup"/> z aktualnym imieniem, nazwiskiem, adresem e-mail oraz przypisaną parafią,
    /// a po zapisie aktualizuje profil w API i odświeża dane z nowego tokenu oraz widok parafii.
    /// </summary>
    /// <param name="sender">Kontrolka wywołująca otwarcie okna edycji danych osobowych.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia lub kliknięcia.</param>
    private async void UserEditTapped(object sender, EventArgs e)
    {
        if (_isEditingUser)
        {
            return;
        }

        _isEditingUser = true;
        try
        {
            var parishesResult = await _parishService.AllParish();
            if (!parishesResult.isSuccess || parishesResult.Data is null)
            {
                await DisplayAlertAsync("Błąd", $"Nie udało się pobrać listy parafii: {parishesResult.ErrorMessage}", "OK");
                return;
            }

            int? currentParishId = isParish && Parish > 0 ? Parish : null;
            var popup = new EditUserPopup(UserName, UserSurname, UserEmail, parishesResult.Data, currentParishId);
            var result = await this.ShowPopupAsync<EditUserResult>(popup);

            if (result?.Result is EditUserResult data && !result.WasDismissedByTappingOutsideOfPopup)
            {
                var updateResult = await _authService.UpdateUserAsync(UserId, data.Name, data.Surname, data.Email, data.ParishId);

                if (updateResult)
                {
                    await DecodeToken(_authService.Token);
                    await RefreshUserParishAsync();
                    RosariesShow();
                    await DisplayAlertAsync("Sukces", "Dane użytkownika zostały zapisane.", "OK");
                }
                else
                {
                    await DisplayAlertAsync("Błąd", "Wystąpił błąd podczas zmiany danych spróbuj ponownie", "OK");
                }
            }
        }
        finally
        {
            _isEditingUser = false;
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie opcji zmiany hasła dostępu do konta użytkownika.
    /// Otwiera okno modalne <see cref="EditPasswordPopup"/> i po jego zatwierdzeniu przekazuje stare oraz nowe hasło do <see cref="AuthService"/>.
    /// </summary>
    /// <param name="sender">Kontrolka wywołująca otwarcie okna zmiany hasła.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia lub kliknięcia.</param>
    private async void PasswordEditTapped(object sender, EventArgs e)
    {
        var result = await this.ShowPopupAsync<EditPasswordResult>(new EditPasswordPopup());

        if (result?.Result is EditPasswordResult data && !result.WasDismissedByTappingOutsideOfPopup)
        {
            var updateResult = await _authService.UpdatePasswordAsync(UserId, result.Result.OldPassword, result.Result.NewPassword);
            if (updateResult)
            {
                await DisplayAlertAsync("Sukces", "Dane użytkownika zostały zapisane.", "OK");
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Wystąpił błąd podczas zmiany danych spróbuj ponownie", "OK");
            }
        }
    }

    /// <summary>
    /// Obsługuje żądanie trwałego usunięcia konta użytkownika z systemu.
    /// Wymaga podania aktualnego hasła w polu <c>PasswordEntry</c>, a po pomyślnym usunięciu danych przez API wyświetla potwierdzenie i wraca na stronę główną <c>//Home</c>.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku usuwania konta wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia lub kliknięcia.</param>
    private async void DeleteTapped(object sender, EventArgs e)
    {
        string password = PasswordEntry.Text;
        if (string.IsNullOrEmpty(password))
        {
            await DisplayAlertAsync("Błąd", "Wpisz aktualne hasło, aby usunąć konto.", "OK");
            return;
        }

        bool confirmed = await DisplayAlertAsync(
            "Potwierdzenie usunięcia konta",
            "Czy na pewno chcesz trwale usunąć swoje konto oraz powiązane dane? Tej operacji nie można cofnąć.",
            "Usuń konto",
            "Anuluj");

        if (!confirmed)
        {
            return;
        }

        var result = await _authService.deleteUser(UserId, password);
        if (result)
        {
            PasswordEntry.Text = string.Empty;
            await DisplayAlertAsync("Sukces", "Twoje konto oraz powiązane dane zostały usunięte.", "OK");
            await Shell.Current.GoToAsync("//Home");
        }
        else
        {
            await DisplayAlertAsync("Błąd", "Nie udało się usunąć konta. Sprawdź poprawność hasła i spróbuj ponownie.", "OK");
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku powrotu w nagłówku strony profilu.
    /// Cofa nawigację Shell do poprzedniego ekranu bez animacji przejścia.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku Wstecz wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void BackButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("..", false);
    }
}
