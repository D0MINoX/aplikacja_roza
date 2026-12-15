using MauiApp1.Models;
using MauiApp1.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Strona administracyjna udostępniająca pełne opcje zarządzania wybraną różą różańcową.
/// Pozwala przejść do weryfikacji członków (role 0–2), a dla administratora i głównego zelatora (role 0–1) także zmieniać nazwę róży, przypisanego zelatora oraz trwale usuwać różę.
/// </summary>
[QueryProperty(nameof(RosaryId), "RosaryId")]
public partial class RosaryMenagementPage : ContentPage
{
    private readonly AdminService _adminService;
    private readonly AuthService _authService;

    private List<(int Id, string Label)> _zelatorOptions = new();
    private AdminRosaryDetails? _details;
    private int _userRole = 4;
    private bool _isBusy;

    public int RosaryId { get; set; }

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="RosaryMenagementPage"/> oraz powiązane kontrolki interfejsu XAML.
    /// Zapisuje referencje do serwisów administracyjnego oraz uwierzytelniania.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny obsługujący szczegóły, edycję i usuwanie róży.</param>
    /// <param name="authService">Serwis uwierzytelniania dostarczający token JWT do określenia zakresu uprawnień roli.</param>
    public RosaryMenagementPage(AdminService adminService, AuthService authService)
    {
        _adminService = adminService;
        _authService = authService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony zarządzania różą.
    /// Odczytuje rolę użytkownika, uwidacznia sekcje edycji i usuwania dla ról 0–1 oraz pobiera z API bieżące szczegóły róży i listę zelatorów.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        DecodeUserRole();
        bool canModifyRosary = _userRole is 0 or 1;
        EditRosarySection.IsVisible = canModifyRosary;
        DeleteRosarySection.IsVisible = canModifyRosary;

        if (RosaryId > 0)
        {
            await LoadRosaryDetailsAsync(canModifyRosary);
        }
    }

    /// <summary>
    /// Odczytuje rolę zalogowanego użytkownika z aktywnego tokenu JWT.
    /// </summary>
    private void DecodeUserRole()
    {
        if (string.IsNullOrEmpty(_authService.Token))
        {
            _userRole = 4;
            return;
        }

        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);
        var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        _userRole = int.TryParse(roleClaim?.Value, out int parsed) ? parsed : 4;
    }

    /// <summary>
    /// Pobiera z serwera szczegółowe dane wybranej róży oraz (dla uprawnionych ról) listę zelatorów do wypełnienia formularza edycji.
    /// </summary>
    /// <param name="loadZelators">Określa, czy należy dodatkowo pobrać listę kandydatów na zelatora róży.</param>
    /// <returns>Zadanie asynchroniczne reprezentujące odświeżenie danych strony.</returns>
    private async Task LoadRosaryDetailsAsync(bool loadZelators)
    {
        var detailsResult = await _adminService.GetRosaryDetailsAsync(RosaryId);
        if (detailsResult.isSuccess && detailsResult.Data != null)
        {
            _details = detailsResult.Data;
            RosaryTitleLabel.Text = _details.Name;
            RosaryMetaLabel.Text = $"Parafia: {_details.ParishName} • Członkowie: {_details.MemberCount}/20 • Zelator: {_details.ZelatorName}";
            RosaryNameEntry.Text = _details.Name;
        }
        else
        {
            RosaryMetaLabel.Text = detailsResult.ErrorMessage ?? "Nie udało się pobrać szczegółów róży.";
        }

        if (loadZelators)
        {
            _zelatorOptions = new List<(int Id, string Label)>
            {
                (0, "Brak przypisanego zelatora")
            };

            var zelatorsResult = await _adminService.AdminZelators();
            if (zelatorsResult.isSuccess && zelatorsResult.Data != null)
            {
                foreach (var z in zelatorsResult.Data)
                {
                    string roleSuffix = z.UserRole == 1 ? " (Zelator główny)" : string.Empty;
                    _zelatorOptions.Add((z.UserId, $"{z.UserName} {z.UserSurname}".Trim() + roleSuffix));
                }
            }

            ZelatorPicker.ItemsSource = _zelatorOptions.Select(o => o.Label).ToList();

            if (_details?.ZelatorId != null)
            {
                int idx = _zelatorOptions.FindIndex(z => z.Id == _details.ZelatorId.Value);
                ZelatorPicker.SelectedIndex = idx >= 0 ? idx : 0;
            }
            else
            {
                ZelatorPicker.SelectedIndex = 0;
            }
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka weryfikacji użytkowników należących lub kandydujących do róży.
    /// Przekazuje identyfikator bieżącej róży (<see cref="RosaryId"/>) w parametrach nawigacji i otwiera stronę <c>UserVerification</c>.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka weryfikacji członków wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void UserVerification_Tapped(object sender, TappedEventArgs e)
    {
        var navigationParameter = new Dictionary<string, object>
        {
            { "RosaryId", RosaryId }
        };
        await Shell.Current.GoToAsync("UserVerification", navigationParameter);
    }

    /// <summary>
    /// Waliduje formularz edycji róży i wysyła zaktualizowaną nazwę oraz ewentualną zmianę zelatora do API.
    /// </summary>
    /// <param name="sender">Przycisk zapisu zmian.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void SaveRosary_Clicked(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        string newName = RosaryNameEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(newName))
        {
            await DisplayAlertAsync("Brak nazwy", "Wpisz nazwę róży różańcowej.", "OK");
            return;
        }

        int? selectedZelatorId = null;
        if (ZelatorPicker.SelectedIndex >= 0 && ZelatorPicker.SelectedIndex < _zelatorOptions.Count)
        {
            selectedZelatorId = _zelatorOptions[ZelatorPicker.SelectedIndex].Id;
        }

        _isBusy = true;
        try
        {
            var result = await _adminService.UpdateRosaryAsync(RosaryId, newName, selectedZelatorId);
            if (result.isSuccess)
            {
                await DisplayAlertAsync("Zapisano", "Dane róży zostały zaktualizowane.", "OK");
                await LoadRosaryDetailsAsync(loadZelators: true);
            }
            else
            {
                await DisplayAlertAsync("Błąd", result.ErrorMessage ?? "Nie udało się zapisać zmian.", "OK");
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Wymaga wyraźnego potwierdzenia i trwale usuwa bieżącą różę różańcową z bazy danych, a następnie cofa nawigację do listy róż.
    /// </summary>
    /// <param name="sender">Przycisk usuwania róży.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void DeleteRosary_Clicked(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        string displayName = string.IsNullOrWhiteSpace(_details?.Name) ? "wybrana róża" : _details.Name;
        bool confirm = await DisplayAlertAsync(
            "Potwierdź usunięcie róży",
            $"Czy na pewno chcesz trwale usunąć różę \"{displayName}\" wraz z jej ogłoszeniami, przypisaniami członków i numerami zewnętrznymi?\n\nTej operacji nie można cofnąć.",
            "USUŃ RÓŻĘ",
            "Anuluj");

        if (!confirm)
        {
            return;
        }

        _isBusy = true;
        try
        {
            var result = await _adminService.DeleteRosaryAsync(RosaryId);
            if (result.isSuccess)
            {
                await DisplayAlertAsync("Usunięto", $"Róża \"{displayName}\" została usunięta.", "OK");
                await Shell.Current.GoToAsync("..");
            }
            else
            {
                await DisplayAlertAsync("Błąd usuwania", result.ErrorMessage ?? "Nie udało się usunąć róży.", "OK");
            }
        }
        finally
        {
            _isBusy = false;
        }
    }
}
