using MauiApp1.Components;
using MauiApp1.Models;
using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego umożliwiająca utworzenie nowej róży różańcowej w wybranej parafii.
/// W zależności od roli zalogowanego użytkownika (administrator lub zelator główny) udostępnia przeszukiwalną listę parafii (filtrowaną po miejscowości i nazwie)
/// albo automatycznie wybiera parafię zelatora oraz ładuje opcjonalną listę zelatorów.
/// </summary>
[QueryProperty(nameof(UserRole), "UserRole")]
[QueryProperty(nameof(UserId), "UserId")]
public partial class RosaryAddPage : ContentPage
{
    public int UserRole { get; set; }
    public int UserId { get; set; }

    private readonly AdminService _adminService;
    private readonly ParishService _parishService;

    private List<Parish> _allParishes = new();
    private Parish? _selectedParish;
    private List<(int? Id, string Label)> _zelatorOptions = new();
    private bool _updatingCityFilter;
    private bool _isBusy;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="RosaryAddPage"/> oraz powiązane elementy widoku XAML.
    /// Zapisuje referencje do serwisów administracji i parafii wykorzystywanych przy wypełnianiu formularza i tworzeniu róży.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny pobierający listę zelatorów oraz rejestrujący nową różę.</param>
    /// <param name="parishService">Serwis parafii dostarczający listę wszystkich parafii lub parafię przypisaną do użytkownika.</param>
    public RosaryAddPage(AdminService adminService, ParishService parishService)
    {
        _adminService = adminService;
        _parishService = parishService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana w momencie wyświetlenia strony tworzenia nowej róży.
    /// Uruchamia asynchroniczne ładowanie kandydatów na zelatora oraz listy dostępnych parafii.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await Task.WhenAll(LoadUsersAsync(), LoadParishesAsync());
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę użytkowników uprawnionych do pełnienia roli zelatora róży i zasila nią kontrolkę <c>ZelatorPicker</c>,
    /// dodając domyślną opcję braku przypisanego zelatora. Brak wolnych kandydatów nie blokuje utworzenia róży.
    /// </summary>
    private async Task LoadUsersAsync()
    {
        var result = await _adminService.AdminZelators();

        _zelatorOptions = new List<(int? Id, string Label)>
        {
            (null, "Brak przypisanego zelatora")
        };

        if (result.isSuccess && result.Data != null)
        {
            foreach (var user in result.Data)
            {
                string roleSuffix = user.UserRole == 1 ? " (Zelator główny)" : string.Empty;
                _zelatorOptions.Add((user.UserId, $"{user.UserId} {user.UserName} {user.UserSurname}{roleSuffix}"));
            }
        }

        ZelatorPicker.ItemsSource = _zelatorOptions.Select(o => o.Label).ToList();
        ZelatorPicker.SelectedIndex = 0;
    }

    /// <summary>
    /// Wypełnia sekcję wyboru parafii zależnie od roli zalogowanego użytkownika.
    /// Dla głównego administratora (rola 0) pobiera wszystkie parafie i udostępnia filtrowanie po miejscowości oraz nazwie,
    /// natomiast dla zelatora głównego automatycznie zaznacza jego własną parafię.
    /// </summary>
    private async Task LoadParishesAsync()
    {
        if (UserRole == 0)
        {
            ParishFilterSection.IsVisible = true;
            var result = await _parishService.AllParish();
            if (result.isSuccess && result.Data != null)
            {
                _allParishes = result.Data;
                _updatingCityFilter = true;
                try
                {
                    CityPicker.ItemsSource = ParishPickerPopup.BuildCityOptions(_allParishes);
                    CityPicker.SelectedIndex = 0;
                }
                finally
                {
                    _updatingCityFilter = false;
                }

                if (_selectedParish != null)
                {
                    _selectedParish = _allParishes.FirstOrDefault(p => p.Id == _selectedParish.Id);
                }

                UpdateSelectedParishLabel();
                RefreshParishList();
            }
            else
            {
                _allParishes = new List<Parish>();
                _selectedParish = null;
                UpdateSelectedParishLabel();
                ParishListContainer.Children.Clear();
                await DisplayAlertAsync("Błąd", result.ErrorMessage ?? "Nie udało się pobrać listy parafii.", "OK");
            }
        }
        else
        {
            ParishFilterSection.IsVisible = false;
            var result = await _parishService.GetUserParish(UserId);
            if (result.isSuccess && result.Data != null)
            {
                _allParishes = new List<Parish> { result.Data };
                _selectedParish = result.Data;
                UpdateSelectedParishLabel();
            }
            else
            {
                _allParishes = new List<Parish>();
                _selectedParish = null;
                UpdateSelectedParishLabel();
                await DisplayAlertAsync("Błąd", result.ErrorMessage ?? "Nie udało się pobrać przypisanej parafii.", "OK");
            }
        }
    }

    /// <summary>
    /// Aktualizuje etykietę prezentującą nazwę (i opcjonalnie miejscowość) aktualnie wybranej parafii.
    /// </summary>
    private void UpdateSelectedParishLabel()
    {
        if (_selectedParish == null)
        {
            SelectedParishLabel.Text = "Wybrana: brak";
            return;
        }

        string citySuffix = string.IsNullOrWhiteSpace(_selectedParish.City)
            ? string.Empty
            : $" ({_selectedParish.City.Trim()})";
        SelectedParishLabel.Text = $"Wybrana: {_selectedParish.Name}{citySuffix}";
    }

    /// <summary>
    /// Odświeża listę kafelków parafii pasujących do wybranej miejscowości oraz wpisanej frazy wyszukiwania,
    /// podświetlając aktualnie wybraną parafię.
    /// </summary>
    private void RefreshParishList()
    {
        string query = ParishSearchEntry.Text ?? string.Empty;
        string? selectedCity = CityPicker.SelectedItem as string;
        bool hasCityFilter = !string.IsNullOrWhiteSpace(selectedCity) && selectedCity != ParishPickerPopup.AllCitiesOption;

        var colorSelected = (Color)Application.Current!.Resources["TertiaryFaded"];
        var borderStyle = (Style)Application.Current.Resources["ListElement"];

        ParishListContainer.BatchBegin();
        try
        {
            ParishListContainer.Children.Clear();
            int count = 0;

            foreach (var parish in _allParishes)
            {
                if (!ParishPickerPopup.MatchesParish(parish, query, selectedCity))
                {
                    continue;
                }

                var border = new Border { Style = borderStyle };
                if (_selectedParish?.Id == parish.Id)
                {
                    border.BackgroundColor = colorSelected;
                }

                var captured = parish;
                var tap = new TapGestureRecognizer();
                tap.Tapped += (_, _) =>
                {
                    _selectedParish = captured;
                    UpdateSelectedParishLabel();
                    RefreshParishList();
                };
                border.GestureRecognizers.Add(tap);

                var nameLabel = new Label { Text = parish.Name };
                if (!string.IsNullOrWhiteSpace(parish.City))
                {
                    var cityLabel = new Label
                    {
                        Text = parish.City.Trim(),
                        FontSize = 12
                    };
                    cityLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");
                    border.Content = new VerticalStackLayout
                    {
                        Spacing = 2,
                        Children = { nameLabel, cityLabel }
                    };
                }
                else
                {
                    border.Content = nameLabel;
                }

                ParishListContainer.Children.Add(border);
                count++;
            }

            if (count == 0 && (!string.IsNullOrWhiteSpace(query) || hasCityFilter))
            {
                var empty = new Label
                {
                    Text = "Nie znaleziono parafii.",
                    HorizontalTextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 10)
                };
                empty.SetDynamicResource(Label.TextColorProperty, "FadedText");
                ParishListContainer.Children.Add(empty);
            }
        }
        finally
        {
            ParishListContainer.BatchCommit();
        }
    }

    private void CityPicker_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_updatingCityFilter)
        {
            return;
        }

        RefreshParishList();
    }

    private void ParishSearchEntry_TextChanged(object? sender, TextChangedEventArgs e)
    {
        RefreshParishList();
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku zatwierdzającego utworzenie nowej róży różańcowej.
    /// Waliduje nazwę róży oraz wybraną parafię (zelator jest opcjonalny), wysyła żądanie rejestracji przez <see cref="AdminService"/> i czyści formularz po powodzeniu.
    /// </summary>
    /// <param name="sender">Przycisk formularza inicjujący utworzenie róży.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Register_Clicked(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        string name = NameEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            await DisplayAlertAsync("Brak nazwy", "Wpisz nazwę nowej róży różańcowej.", "OK");
            return;
        }

        if (_selectedParish == null || _selectedParish.Id <= 0)
        {
            await DisplayAlertAsync("Brak parafii", "Wybierz parafię dla nowej róży.", "OK");
            return;
        }

        int? zelatorId = null;
        if (ZelatorPicker.SelectedIndex >= 0 && ZelatorPicker.SelectedIndex < _zelatorOptions.Count)
        {
            zelatorId = _zelatorOptions[ZelatorPicker.SelectedIndex].Id;
        }

        _isBusy = true;
        try
        {
            bool isSuccess = await _adminService.RegisterAsync(name, _selectedParish.Id, zelatorId);
            if (isSuccess)
            {
                await DisplayAlertAsync("Sukces", "Róża została utworzona!", "OK");
                NameEntry.Text = string.Empty;
                ZelatorPicker.SelectedIndex = 0;
                await LoadUsersAsync();
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Rejestracja róży nie powiodła się. Sprawdź, czy róża już nie istnieje.", "OK");
            }
        }
        finally
        {
            _isBusy = false;
        }
    }
}
