using MauiApp1.Components;
using MauiApp1.Models;
using MauiApp1.Services;
using Microsoft.Maui.Controls.Shapes;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego umożliwiająca administratorowi oraz głównemu zelatorowi
/// tworzenie i edycję intencji parafialnych w formacie HTML (edytor Quill <c>editor.html</c>).
/// </summary>
[QueryProperty(nameof(UserRole), "UserRole")]
[QueryProperty(nameof(UserId), "UserId")]
[QueryProperty(nameof(Mode), "Mode")]
public partial class ParishIntentionsPage : ContentPage
{
    private static readonly string[] MonthNames =
    {
        "Styczeń", "Luty", "Marzec", "Kwiecień", "Maj", "Czerwiec",
        "Lipiec", "Sierpień", "Wrzesień", "Październik", "Listopad", "Grudzień"
    };

    private readonly ParishService _parishService;
    private List<Parish> _allParishes = new();
    private int? _selectedParishId;
    private int _selectedMonth = DateTime.Now.Month;
    private bool _isInitializingMonth;
    private bool _isWebViewLoaded;
    private bool _isBusy;

    public int UserRole { get; set; } = 4;
    public int UserId { get; set; }
    public string Mode { get; set; } = "Parish";

    private bool IsPapalMode => string.Equals(Mode, "Papal", StringComparison.OrdinalIgnoreCase);

    public ParishIntentionsPage(ParishService parishService)
    {
        _parishService = parishService;
        InitializeComponent();

        _isInitializingMonth = true;
        MonthPicker.ItemsSource = MonthNames;
        MonthPicker.SelectedIndex = Math.Clamp(_selectedMonth - 1, 0, 11);
        _isInitializingMonth = false;
        UpdateContentHeaderLabel();

        HtmlEditorWebView.Navigating += (s, e) =>
        {
            if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                uri.Host != "0.0.0.1" &&
                uri.Host != "0.0.0.0" &&
                uri.Host != "localhost" &&
                !e.Url.EndsWith("editor.html", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
            }
        };

        HtmlEditorWebView.Navigated += async (s, e) =>
        {
            _isWebViewLoaded = true;
            bool isAppDarkTheme = Application.Current?.UserAppTheme == AppTheme.Dark
                || (Application.Current?.UserAppTheme == AppTheme.Unspecified && Application.Current?.RequestedTheme == AppTheme.Dark);
            await HtmlEditorWebView.EvaluateJavaScriptAsync($"setDarkMode({isAppDarkTheme.ToString().ToLower()})");

            if (IsPapalMode)
            {
                await LoadPapalIntentionsAsync();
            }
            else if (_selectedParishId.HasValue && _selectedParishId.Value > 0)
            {
                await LoadSelectedParishIntentionsAsync();
            }
        };

        HtmlEditorWebView.Source = "editor.html";
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (IsPapalMode)
        {
            if (UserRole != 0)
            {
                await DisplayAlertAsync("Brak uprawnień", "Edycja intencji papieskich jest dostępna wyłącznie dla Administratora.", "OK");
                await Shell.Current.GoToAsync("..");
                return;
            }

            Title = "Intencje papieskie";
            HeaderTitleLabel.Text = "Intencje papieskie";
            HeaderSubtitleLabel.Text = "Wpisuj i aktualizuj intencje papieskie widoczne dla wszystkich użytkowników";
            ParishSection.IsVisible = false;
            SaveButton.IsEnabled = true;

            if (_isWebViewLoaded)
            {
                await LoadPapalIntentionsAsync();
            }
            return;
        }

        Title = "Intencje parafialne";
        HeaderTitleLabel.Text = "Intencje parafialne";
        HeaderSubtitleLabel.Text = "Wpisuj i aktualizuj intencje modlitewne dla parafii";
        ParishSection.IsVisible = true;

        if (UserRole > 1)
        {
            await DisplayAlertAsync("Brak uprawnień", "Edycja intencji parafialnych jest dostępna wyłącznie dla Administratora i Głównego Zelatora.", "OK");
            await Shell.Current.GoToAsync("..");
            return;
        }

        await InitializeParishSelectionAsync();
    }

    private async Task InitializeParishSelectionAsync()
    {
        SetLoading(true);
        try
        {
            if (UserRole == 0)
            {
                ParishFilterSection.IsVisible = true;
                var result = await _parishService.AllParish();
                _allParishes = result.isSuccess && result.Data != null
                    ? result.Data.OrderBy(p => p.Name).ToList()
                    : new List<Parish>();

                CityPicker.ItemsSource = ParishPickerPopup.BuildCityOptions(_allParishes);
                CityPicker.SelectedIndex = 0;

                if (_selectedParishId == null && _allParishes.Count > 0)
                {
                    _selectedParishId = _allParishes[0].Id;
                }

                UpdateSelectedParishLabel();
                RefreshParishList();

                if (_isWebViewLoaded && _selectedParishId.HasValue)
                {
                    await LoadSelectedParishIntentionsAsync();
                }
            }
            else
            {
                ParishFilterSection.IsVisible = false;
                var parishResult = await _parishService.GetUserParish(UserId);
                if (parishResult.isSuccess && parishResult.Data != null && parishResult.Data.Id > 0)
                {
                    _selectedParishId = parishResult.Data.Id;
                    SelectedParishLabel.Text = $"Wybrana: {parishResult.Data.Name}";
                    if (_isWebViewLoaded)
                    {
                        await LoadSelectedParishIntentionsAsync();
                    }
                }
                else
                {
                    _selectedParishId = null;
                    SelectedParishLabel.Text = "Brak przypisanej parafii";
                    SaveButton.IsEnabled = false;
                    await DisplayAlertAsync("Brak parafii", "Twoje konto nie ma przypisanej parafii, dla której można wpisać intencje.", "OK");
                }
            }
        }
        finally
        {
            SetLoading(false);
        }
    }

    private void UpdateSelectedParishLabel()
    {
        var selected = _allParishes.FirstOrDefault(p => p.Id == _selectedParishId);
        SelectedParishLabel.Text = selected != null
            ? $"Wybrana: {selected.Name}"
            : "Wybrana: brak";
    }

    private void RefreshParishList()
    {
        string query = ParishSearchEntry.Text ?? string.Empty;
        string? selectedCity = CityPicker.SelectedItem as string;
        bool hasCityFilter = !string.IsNullOrWhiteSpace(selectedCity) && selectedCity != ParishPickerPopup.AllCitiesOption;

        ParishListContainer.BatchBegin();
        try
        {
            ParishListContainer.Children.Clear();
            int shown = 0;

            foreach (var parish in _allParishes)
            {
                if (hasCityFilter && !ParishPickerPopup.MatchesCity(parish.City, selectedCity))
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(query)
                    && !ParishPickerPopup.Matches(parish.Name, query)
                    && !ParishPickerPopup.Matches(parish.City ?? string.Empty, query))
                {
                    continue;
                }

                shown++;
                bool isSelected = parish.Id == _selectedParishId;

                var border = new Border
                {
                    Padding = new Thickness(12, 8),
                    StrokeThickness = isSelected ? 2 : 1,
                    StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10) }
                };
                border.SetDynamicResource(Border.BackgroundColorProperty, isSelected ? "Secondary" : "Primary");
                border.SetDynamicResource(Border.StrokeProperty, isSelected ? "Tertiary" : "Accent");

                var stack = new VerticalStackLayout { Spacing = 1, InputTransparent = true };
                var nameLabel = new Label
                {
                    Text = parish.Name,
                    FontSize = 14,
                    FontAttributes = isSelected ? FontAttributes.Bold : FontAttributes.None,
                    LineBreakMode = LineBreakMode.WordWrap
                };
                nameLabel.SetDynamicResource(Label.TextColorProperty, "Text");
                stack.Add(nameLabel);

                if (!string.IsNullOrWhiteSpace(parish.City))
                {
                    var cityLabel = new Label
                    {
                        Text = parish.City,
                        FontSize = 12
                    };
                    cityLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");
                    stack.Add(cityLabel);
                }

                border.Content = stack;

                var capturedParish = parish;
                var tap = new TapGestureRecognizer();
                tap.Tapped += async (s, e) =>
                {
                    ParishSearchEntry.Unfocus();
                    if (_selectedParishId == capturedParish.Id)
                    {
                        return;
                    }

                    _selectedParishId = capturedParish.Id;
                    UpdateSelectedParishLabel();
                    RefreshParishList();
                    await LoadSelectedParishIntentionsAsync();
                };
                border.GestureRecognizers.Add(tap);

                ParishListContainer.Children.Add(border);
            }

            if (shown == 0)
            {
                var empty = new Label
                {
                    Text = "Brak parafii spełniających kryteria.",
                    FontSize = 13,
                    HorizontalTextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 6)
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
        RefreshParishList();
    }

    private void ParishSearchEntry_TextChanged(object? sender, TextChangedEventArgs e)
    {
        RefreshParishList();
    }

    private string SelectedMonthName => MonthNames[Math.Clamp(_selectedMonth - 1, 0, 11)];

    private void UpdateContentHeaderLabel()
    {
        ContentHeaderLabel.Text = $"Treść intencji – {SelectedMonthName}";
    }

    private async void MonthPicker_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_isInitializingMonth || MonthPicker.SelectedIndex < 0 || MonthPicker.SelectedIndex >= MonthNames.Length)
        {
            return;
        }

        _selectedMonth = MonthPicker.SelectedIndex + 1;
        UpdateContentHeaderLabel();

        if (!_isWebViewLoaded)
        {
            return;
        }

        if (IsPapalMode)
        {
            await LoadPapalIntentionsAsync();
        }
        else if (_selectedParishId.HasValue && _selectedParishId.Value > 0)
        {
            await LoadSelectedParishIntentionsAsync();
        }
    }

    private async Task LoadPapalIntentionsAsync()
    {
        if (!_isWebViewLoaded)
        {
            return;
        }

        SetLoading(true);
        try
        {
            var (isSuccess, content, _, _) = await _parishService.GetPapalIntentionsAsync(_selectedMonth);
            string html = isSuccess ? (content ?? string.Empty) : string.Empty;
            string safeHtml = System.Web.HttpUtility.JavaScriptStringEncode(html);
            await HtmlEditorWebView.EvaluateJavaScriptAsync($"setHtml(\"{safeHtml}\")");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"LoadPapalIntentionsAsync error: {ex.Message}");
        }
        finally
        {
            SetLoading(false);
        }
    }

    private async Task LoadSelectedParishIntentionsAsync()
    {
        if (!_isWebViewLoaded || !_selectedParishId.HasValue || _selectedParishId.Value <= 0)
        {
            return;
        }

        SetLoading(true);
        try
        {
            var (isSuccess, data, _) = await _parishService.GetParishIntentionsAsync(_selectedParishId.Value, _selectedMonth);
            string html = isSuccess && data != null ? (data.Content ?? string.Empty) : string.Empty;
            string safeHtml = System.Web.HttpUtility.JavaScriptStringEncode(html);
            await HtmlEditorWebView.EvaluateJavaScriptAsync($"setHtml(\"{safeHtml}\")");
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"LoadSelectedParishIntentionsAsync error: {ex.Message}");
        }
        finally
        {
            SetLoading(false);
        }
    }

    private async void Save_Clicked(object? sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        if (!IsPapalMode && (!_selectedParishId.HasValue || _selectedParishId.Value <= 0))
        {
            await DisplayAlertAsync("Brak wyboru", "Wybierz parafię przed zapisaniem intencji.", "OK");
            return;
        }

        _isBusy = true;
        SetLoading(true);
        try
        {
            string? htmlResult = await HtmlEditorWebView.EvaluateJavaScriptAsync("getHtml()");
            string content = string.IsNullOrEmpty(htmlResult)
                ? string.Empty
                : System.Text.RegularExpressions.Regex.Unescape(htmlResult).Trim('"');

            if (content == "<p><br></p>")
            {
                content = string.Empty;
            }

            string monthName = SelectedMonthName;

            if (IsPapalMode)
            {
                bool confirmPapal = await DisplayAlertAsync(
                    "Potwierdzenie",
                    string.IsNullOrWhiteSpace(content)
                        ? $"Pole intencji papieskich ({monthName}) jest puste. Czy chcesz je wyczyścić?"
                        : $"Czy na pewno chcesz zapisać intencje papieskie na miesiąc: {monthName}?",
                    "Tak",
                    "Anuluj");

                if (!confirmPapal)
                {
                    return;
                }

                var (isSuccessPapal, errorPapal) = await _parishService.UpdatePapalIntentionsAsync(content, _selectedMonth);
                if (isSuccessPapal)
                {
                    Preferences.Default.Set($"PapalIntentionsHtml_m{_selectedMonth}", content);
                    await DisplayAlertAsync("Zapisano", $"Intencje papieskie ({monthName}) zostały zaktualizowane.", "OK");
                }
                else
                {
                    await DisplayAlertAsync("Błąd", errorPapal ?? "Nie udało się zapisać intencji papieskich.", "OK");
                }

                return;
            }

            bool confirm = await DisplayAlertAsync(
                "Potwierdzenie",
                string.IsNullOrWhiteSpace(content)
                    ? $"Pole intencji ({monthName}) jest puste. Czy chcesz wyczyścić zapisane intencje dla tej parafii?"
                    : $"Czy na pewno chcesz zapisać intencje parafialne na miesiąc: {monthName}?",
                "Tak",
                "Anuluj");

            if (!confirm)
            {
                return;
            }

            var (isSuccess, errorMessage) = await _parishService.UpdateParishIntentionsAsync(_selectedParishId!.Value, content, _selectedMonth);
            if (isSuccess)
            {
                Preferences.Default.Set($"ParishIntentions_{_selectedParishId.Value}_m{_selectedMonth}", content);
                await DisplayAlertAsync("Zapisano", $"Intencje parafialne ({monthName}) zostały zaktualizowane.", "OK");
            }
            else
            {
                await DisplayAlertAsync("Błąd", errorMessage ?? "Nie udało się zapisać intencji parafialnych.", "OK");
            }
        }
        finally
        {
            _isBusy = false;
            SetLoading(false);
        }
    }

    private void SetLoading(bool loading)
    {
        LoadingIndicator.IsVisible = loading;
        LoadingIndicator.IsRunning = loading;
    }
}
