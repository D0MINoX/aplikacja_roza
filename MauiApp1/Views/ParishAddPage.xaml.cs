using MauiApp1.Models;
using MauiApp1.Services;
using Microsoft.Maui.Controls.Shapes;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego umożliwiająca pełne zarządzanie parafiami w systemie:
/// tworzenie nowych parafii z przypisaniem głównego zelatora, przegląd wykazu istniejących parafii wraz z liczbą róż, edycję nazwy i zelatora oraz usuwanie pustych parafii.
/// </summary>
public partial class ParishAddPage : ContentPage
{
    private readonly AdminService _adminService;

    private List<AdminUserView> _freeMainZelators = new();
    private List<(int? Id, string Label)> _createZelatorOptions = new();
    private List<AdminParishDetails> _parishes = new();
    private List<(int Id, string Label)> _editZelatorOptions = new();
    private AdminParishDetails? _editingParish;
    private bool _isBusy;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="ParishAddPage"/> oraz powiązane kontrolki interfejsu XAML.
    /// Zapisuje referencję do serwisu administracyjnego realizującego operacje na parafiach i głównych zelatorach.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny komunikujący się z punktami końcowymi API parafii i użytkowników.</param>
    public ParishAddPage(AdminService adminService)
    {
        _adminService = adminService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy pojawieniu się strony zarządzania parafiami.
    /// Ładuje listę wolnych głównych zelatorów oraz wykaz istniejących parafii z serwera.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RefreshAllDataAsync();
    }

    /// <summary>
    /// Asynchronicznie odświeża zarówno listę nieprzypisanych głównych zelatorów, jak i pełny wykaz istniejących parafii.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące odświeżenie widoku.</returns>
    private async Task RefreshAllDataAsync()
    {
        await Task.WhenAll(LoadFreeMainZelatorsAsync(), LoadParishesListAsync());
    }

    /// <summary>
    /// Pobiera z serwisu administracyjnego listę nieprzypisanych jeszcze głównych zelatorów i zasila nią kontrolkę <c>ZelatorPicker</c>.
    /// Brak wolnych kandydatów nie blokuje przeglądania i edycji istniejących parafii.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące załadowanie kandydatów na głównego zelatora.</returns>
    private async Task LoadFreeMainZelatorsAsync()
    {
        var result = await _adminService.AdminMainZelators();
        _freeMainZelators = result.isSuccess && result.Data != null
            ? result.Data
            : new List<AdminUserView>();

        _createZelatorOptions = new List<(int? Id, string Label)>
        {
            (null, "Brak przypisanego głównego zelatora")
        };

        foreach (var user in _freeMainZelators)
        {
            _createZelatorOptions.Add((user.UserId, $"{user.UserId} {user.UserName} {user.UserSurname}"));
        }

        ZelatorPicker.ItemsSource = _createZelatorOptions.Select(o => o.Label).ToList();
        ZelatorPicker.SelectedIndex = 0;
    }

    /// <summary>
    /// Pobiera z serwera szczegółową listę wszystkich parafii i renderuje karty zarządzania wewnątrz <c>ParishesListContainer</c>.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące pobranie i wyrenderowanie listy parafii.</returns>
    private async Task LoadParishesListAsync()
    {
        var result = await _adminService.GetParishesDetailsAsync();
        ParishesListContainer.Children.Clear();

        if (!result.isSuccess || result.Data == null)
        {
            ParishesCountLabel.Text = string.Empty;
            var errLabel = new Label
            {
                Text = result.ErrorMessage ?? "Nie udało się pobrać listy parafii.",
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(12, 16)
            };
            errLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");
            ParishesListContainer.Children.Add(errLabel);
            return;
        }

        _parishes = result.Data;
        ParishesCountLabel.Text = $"{_parishes.Count}";

        if (_parishes.Count == 0)
        {
            var emptyLabel = new Label
            {
                Text = "Nie utworzono jeszcze żadnej parafii.",
                HorizontalTextAlignment = TextAlignment.Center,
                Margin = new Thickness(12, 16)
            };
            emptyLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");
            ParishesListContainer.Children.Add(emptyLabel);
            return;
        }

        foreach (var parish in _parishes)
        {
            ParishesListContainer.Children.Add(CreateParishCard(parish));
        }
    }

    /// <summary>
    /// Tworzy kartę pojedynczej parafii prezentującą jej nazwę, przypisanego głównego zelatora, liczbę róż oraz przyciski Edytuj i Usuń.
    /// </summary>
    /// <param name="parish">Model szczegółów parafii pobrany z API.</param>
    /// <returns>Gotowa kontrolka <see cref="Border"/> przeznaczona na listę istniejących parafii.</returns>
    private Border CreateParishCard(AdminParishDetails parish)
    {
        var card = new Border
        {
            StrokeThickness = 1,
            Padding = new Thickness(16, 14),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(14) }
        };
        card.SetDynamicResource(Border.BackgroundColorProperty, "Primary");
        card.SetDynamicResource(Border.StrokeProperty, "Accent");

        var titleLabel = new Label
        {
            Text = parish.Name,
            FontSize = 16,
            FontAttributes = FontAttributes.Bold
        };
        titleLabel.SetDynamicResource(Label.TextColorProperty, "Text");

        var cityPrefix = string.IsNullOrWhiteSpace(parish.City) ? string.Empty : $"Miejscowość: {parish.City} • ";
        var metaLabel = new Label
        {
            Text = $"{cityPrefix}Główny Zelator: {parish.MainZelatorName} • Róże: {parish.RosariesCount}",
            FontSize = 12
        };
        metaLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");

        var infoStack = new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Spacing = 3,
            Children = { titleLabel, metaLabel }
        };

        var editBtn = new Button
        {
            Text = "Edytuj",
            FontSize = 12,
            CornerRadius = 10,
            Padding = new Thickness(12, 6),
            HeightRequest = 36
        };
        editBtn.SetDynamicResource(Button.BackgroundColorProperty, "Secondary");
        editBtn.TextColor = (Color)Application.Current.Resources["TextOnSecondary"];
        editBtn.Clicked += (s, e) => StartEditingParish(parish);

        var deleteBtn = new Button
        {
            Text = "Usuń",
            FontSize = 12,
            CornerRadius = 10,
            Padding = new Thickness(12, 6),
            HeightRequest = 36,
            BackgroundColor = Color.FromArgb("#B02A2A"),
            TextColor = Colors.White
        };
        deleteBtn.Clicked += async (s, e) => await DeleteParishAsync(parish);

        var buttonsStack = new HorizontalStackLayout
        {
            Spacing = 8,
            VerticalOptions = LayoutOptions.Center,
            Children = { editBtn, deleteBtn }
        };

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 12
        };
        grid.Add(infoStack, 0, 0);
        grid.Add(buttonsStack, 1, 0);

        card.Content = grid;
        return card;
    }

    /// <summary>
    /// Otwiera panel edycji dla wybranej parafii, wypełniając jej aktualną nazwę oraz listę dostępnych opcji głównego zelatora
    /// (opcja odpięcia, bieżący główny zelator oraz wszyscy nieprzypisani główni zelatorzy).
    /// </summary>
    /// <param name="parish">Parafia wybrana do edycji.</param>
    private void StartEditingParish(AdminParishDetails parish)
    {
        _editingParish = parish;
        EditParishHeaderLabel.Text = $"Edycja parafii: {parish.Name}";
        EditParishNameEntry.Text = parish.Name;
        EditParishCityEntry.Text = parish.City ?? string.Empty;

        _editZelatorOptions = new List<(int Id, string Label)>
        {
            (0, "Brak przypisanego głównego zelatora")
        };

        int selectedIndex = 0;
        if (parish.MainZelatorId.HasValue)
        {
            _editZelatorOptions.Add((parish.MainZelatorId.Value, $"{parish.MainZelatorName} (obecny)"));
            selectedIndex = 1;
        }

        foreach (var freeZelator in _freeMainZelators)
        {
            if (parish.MainZelatorId != freeZelator.UserId)
            {
                _editZelatorOptions.Add((freeZelator.UserId, $"{freeZelator.UserName} {freeZelator.UserSurname}"));
            }
        }

        EditParishZelatorPicker.ItemsSource = _editZelatorOptions.Select(o => o.Label).ToList();
        EditParishZelatorPicker.SelectedIndex = selectedIndex;
        EditParishCard.IsVisible = true;
    }

    /// <summary>
    /// Zamyka panel edycji parafii bez zapisywania zmian.
    /// </summary>
    /// <param name="sender">Przycisk anulowania edycji.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private void CancelEditParish_Clicked(object sender, EventArgs e)
    {
        _editingParish = null;
        EditParishCard.IsVisible = false;
    }

    /// <summary>
    /// Zapisuje zmiany nazwy i głównego zelatora aktualnie edytowanej parafii na serwerze i odświeża widok.
    /// </summary>
    /// <param name="sender">Przycisk zapisu zmian edycji parafii.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void SaveEditParish_Clicked(object sender, EventArgs e)
    {
        if (_isBusy || _editingParish == null)
        {
            return;
        }

        string newName = EditParishNameEntry.Text?.Trim() ?? string.Empty;
        string newCity = EditParishCityEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(newName))
        {
            await DisplayAlertAsync("Brak nazwy", "Wpisz nazwę parafii.", "OK");
            return;
        }

        int? zelatorId = null;
        if (EditParishZelatorPicker.SelectedIndex >= 0 && EditParishZelatorPicker.SelectedIndex < _editZelatorOptions.Count)
        {
            zelatorId = _editZelatorOptions[EditParishZelatorPicker.SelectedIndex].Id;
        }

        _isBusy = true;
        try
        {
            var result = await _adminService.UpdateParishAsync(_editingParish.Id, newName, zelatorId, newCity);
            if (result.isSuccess)
            {
                await DisplayAlertAsync("Zapisano", "Dane parafii zostały zaktualizowane.", "OK");
                _editingParish = null;
                EditParishCard.IsVisible = false;
                await RefreshAllDataAsync();
            }
            else
            {
                await DisplayAlertAsync("Błąd", result.ErrorMessage ?? "Nie udało się zaktualizować parafii.", "OK");
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Weryfikuje brak przypisanych róż, prosi o potwierdzenie i usuwa wskazaną parafię za pośrednictwem API.
    /// </summary>
    /// <param name="parish">Parafia przeznaczona do usunięcia.</param>
    /// <returns>Zadanie asynchroniczne reprezentujące operację usunięcia parafii.</returns>
    private async Task DeleteParishAsync(AdminParishDetails parish)
    {
        if (_isBusy)
        {
            return;
        }

        if (parish.RosariesCount > 0)
        {
            await DisplayAlertAsync(
                "Nie można usunąć",
                $"Parafia \"{parish.Name}\" ma przypisane róże różańcowe ({parish.RosariesCount}). Najpierw usuń wszystkie róże należące do tej parafii.",
                "OK");
            return;
        }

        bool confirm = await DisplayAlertAsync(
            "Potwierdź usunięcie parafii",
            $"Czy na pewno chcesz usunąć parafię \"{parish.Name}\"?\nPrzypisania użytkowników do tej parafii zostaną wyzerowane.",
            "USUŃ PARAFIĘ",
            "Anuluj");

        if (!confirm)
        {
            return;
        }

        _isBusy = true;
        try
        {
            var result = await _adminService.DeleteParishAsync(parish.Id);
            if (result.isSuccess)
            {
                if (_editingParish?.Id == parish.Id)
                {
                    _editingParish = null;
                    EditParishCard.IsVisible = false;
                }

                await DisplayAlertAsync("Usunięto", $"Parafia \"{parish.Name}\" została usunięta.", "OK");
                await RefreshAllDataAsync();
            }
            else
            {
                await DisplayAlertAsync("Błąd usuwania", result.ErrorMessage ?? "Nie udało się usunąć parafii.", "OK");
            }
        }
        finally
        {
            _isBusy = false;
        }
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku utworzenia nowej parafii.
    /// Waliduje nazwę parafii oraz wybór głównego zelatora, wysyła żądanie utworzenia parafii do API, a po sukcesie czyści formularz i odświeża listę parafii oraz wolnych zelatorów.
    /// </summary>
    /// <param name="sender">Przycisk formularza zatwierdzający rejestrację nowej parafii.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Register_Clicked(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        string name = NameEntry.Text?.Trim() ?? string.Empty;
        string city = CityEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            await DisplayAlertAsync("Brak nazwy", "Wpisz nazwę nowej parafii.", "OK");
            return;
        }

        int? zelatorId = null;
        if (ZelatorPicker.SelectedIndex >= 0 && ZelatorPicker.SelectedIndex < _createZelatorOptions.Count)
        {
            zelatorId = _createZelatorOptions[ZelatorPicker.SelectedIndex].Id;
        }

        _isBusy = true;
        try
        {
            bool isSuccess = await _adminService.AddParish(name, zelatorId, city);
            if (isSuccess)
            {
                await DisplayAlertAsync("Sukces", "Parafia została utworzona!", "OK");
                NameEntry.Text = string.Empty;
                CityEntry.Text = string.Empty;
                await RefreshAllDataAsync();
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Rejestracja parafii nie powiodła się. Sprawdź, czy parafia już nie istnieje.", "OK");
            }
        }
        finally
        {
            _isBusy = false;
        }
    }
}
