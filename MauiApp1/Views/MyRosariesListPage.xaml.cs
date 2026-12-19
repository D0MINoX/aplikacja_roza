using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Extensions;
using MauiApp1.Components;
using MauiApp1.Models;
using MauiApp1.Services;
using Microsoft.Maui.Controls.Shapes;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Strona przeznaczona dla administratorów i zelatorów głównych prezentująca wykaz róż różańcowych w parafii lub całym systemie.
/// Pozwala zarówno wchodzić do szczegółów wybranej róży, jak i przełączyć widok w tryb wielokrotnego zaznaczania w celu masowej wysyłki wiadomości do wielu lub wszystkich róż jednocześnie.
/// </summary>
public partial class MyRosariesListPage : ContentPage
{
    private readonly AuthService _authService;
    private readonly RosaryService _rosaryService;
    private readonly MessagesService _messagesService;
    private readonly ParishService _parishService;
    private HashSet<int> _selectedRosaries;
    private HashSet<int> _allRosaries;
    private readonly Dictionary<int, string> _rosaryNamesById = new();
    private readonly List<Border> _rosaryCards = new();
    private readonly HashSet<int> _expandedParishIds = new();
    private int _userRole = 5;
    private bool _isSend = false;
    private bool _isLoading = false;

    private sealed record ParishRosaryGroup(int ParishId, string ParishName, string? ParishCity, List<RosaryInfo> Rosaries);

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="MyRosariesListPage"/> oraz kolekcje identyfikatorów róż.
    /// Przypisuje wstrzyknięte serwisy aplikacyjne wykorzystywane podczas odświeżania widoku i rozsyłania wiadomości.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania dostarczający token JWT zalogowanego użytkownika.</param>
    /// <param name="rosaryService">Serwis służący do pobierania listy róż w parafii, róż użytkownika lub wszystkich róż w systemie.</param>
    /// <param name="messagesService">Serwis umożliwiający rozsyłanie nowych wiadomości do wybranych róż.</param>
    /// <param name="parishService">Serwis pozwalający ustalić parafię przypisaną do bieżącego użytkownika.</param>
    public MyRosariesListPage(
        AuthService authService,
        RosaryService rosaryService,
        MessagesService messagesService,
        ParishService parishService)
    {
        InitializeComponent();
        _authService = authService;
        _rosaryService = rosaryService;
        _messagesService = messagesService;
        _parishService = parishService;
        _selectedRosaries = new HashSet<int>();
        _allRosaries = new HashSet<int>();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu listy róż na ekranie.
    /// Weryfikuje uprawnienia użytkownika do masowej wysyłki wiadomości oraz wczytuje listę róż odpowiednią dla jego roli.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        bool canSend = await _authService.CanUserSendSmsAsync();
        SendMessage.IsVisible = canSend;
        if (!canSend && _isSend)
        {
            _isSend = false;
            SendOptionsGrid.IsVisible = false;
            SendMessage.BackgroundColor = (Color)Application.Current.Resources["Primary"];
        }

        UpdateResumeSmsBanner(canSend);
        await RosariesShowAsync();
    }

    /// <summary>
    /// Pobiera listę róż różańcowych odpowiednią dla roli zalogowanego użytkownika (wszystkie róże dla administratora, róże własnej parafii dla głównego zelatora albo przypisane róże dla pozostałych ról).
    /// W głównym wątku UI tworzy kafelki poszczególnych róż wewnątrz <c>RosariesContainer</c> i aktualizuje zbiór <c>_allRosaries</c>.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące załadowanie i wyrenderowanie listy róż.</returns>
    private async Task RosariesShowAsync()
    {
        if (string.IsNullOrEmpty(_authService.Token))
        {
            return;
        }

        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);
        var idClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
        var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        _userRole = int.TryParse(roleClaim?.Value, out int parsedRole) ? parsedRole : 5;
        LeaderChatCard.IsVisible = _userRole == 0 || _userRole == 1;

        if (idClaim != null && int.TryParse(idClaim.Value, out int userId))
        {
            if (_userRole == 0)
            {
                var parishGroups = await LoadAdminRosariesByParishAsync();

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    RosariesContainer.BatchBegin();
                    try
                    {
                        RosariesContainer.Children.Clear();
                        _rosaryCards.Clear();
                        _allRosaries.Clear();
                        _rosaryNamesById.Clear();
                        _selectedRosaries.Clear();

                        if (parishGroups.Count == 0)
                        {
                            RosariesContainer.Children.Add(new Label
                            {
                                Text = "Brak przypisanych róż różańcowych.",
                                HorizontalTextAlignment = TextAlignment.Center,
                                Margin = new Thickness(20, 30),
                                TextColor = (Color)Application.Current.Resources["FadedText"]
                            });
                            return;
                        }

                        foreach (var group in parishGroups)
                        {
                            try
                            {
                                var parishBorder = CreateParishCard(group);
                                RosariesContainer.Children.Add(parishBorder);
                                foreach (var rosary in group.Rosaries)
                                {
                                    _allRosaries.Add(rosary.Id);
                                    _rosaryNamesById[rosary.Id] = rosary.Name;
                                }
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"Błąd tworzenia kafelka parafii: {ex.Message}");
                            }
                        }
                    }
                    finally
                    {
                        RosariesContainer.BatchCommit();
                    }
                });

                return;
            }

            List<RosaryInfo> rosaryInfos = new List<RosaryInfo>();

            if (_userRole == 1)
            {
                var response = await _parishService.GetUserParish(userId);
                if (response.isSuccess && response.Data != null && response.Data.Id > 0)
                {
                    rosaryInfos = await _rosaryService.GetAvailableRosariesAsync(response.Data.Id);
                }
            }
            else
            {
                rosaryInfos = await _rosaryService.GetUserRosariesAsync(userId);
            }

            MainThread.BeginInvokeOnMainThread(() =>
            {
                RosariesContainer.BatchBegin();
                try
                {
                    RosariesContainer.Children.Clear();
                    _rosaryCards.Clear();
                    _allRosaries.Clear();
                    _rosaryNamesById.Clear();
                    _selectedRosaries.Clear();

                    if (rosaryInfos == null || rosaryInfos.Count == 0)
                    {
                        RosariesContainer.Children.Add(new Label
                        {
                            Text = "Brak przypisanych róż różańcowych.",
                            HorizontalTextAlignment = TextAlignment.Center,
                            Margin = new Thickness(20, 30),
                            TextColor = (Color)Application.Current.Resources["FadedText"]
                        });
                        return;
                    }

                    foreach (var rosary in rosaryInfos)
                    {
                        try
                        {
                            var border = CreateRosaryCard(rosary.Name, rosary.Id);
                            RosariesContainer.Children.Add(border);
                            _allRosaries.Add(rosary.Id);
                            _rosaryNamesById[rosary.Id] = rosary.Name;
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Błąd tworzenia kafelka: {ex.Message}");
                        }
                    }
                }
                finally
                {
                    RosariesContainer.BatchCommit();
                }
            });
        }
    }

    /// <summary>
    /// Pobiera róże różańcowe dla administratora i grupuje je według parafii.
    /// Jeśli API zwraca <c>ParishId</c> bezpośrednio w liście wszystkich róż, grupuje je lokalnie; w przeciwnym razie używa listy parafii oraz róż dostępnych w każdej z nich.
    /// </summary>
    /// <returns>Posortowana lista grup parafialnych zawierających co najmniej jedną różę.</returns>
    private async Task<List<ParishRosaryGroup>> LoadAdminRosariesByParishAsync()
    {
        const string unassignedParishName = "Bez przypisanej parafii";
        var rosaryInfos = await _rosaryService.GetAllRosariesAsync() ?? new List<RosaryInfo>();

        if (rosaryInfos.Any(r => r.ParishId.HasValue && r.ParishId.Value > 0))
        {
            return rosaryInfos
                .GroupBy(r => r.ParishId ?? 0)
                .Select(g =>
                {
                    var first = g.First();
                    string parishName = string.IsNullOrWhiteSpace(first.ParishName)
                        ? unassignedParishName
                        : first.ParishName.Trim();
                    string? parishCity = string.IsNullOrWhiteSpace(first.ParishCity)
                        ? null
                        : first.ParishCity.Trim();
                    var sortedRosaries = g
                        .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ToList();

                    return new ParishRosaryGroup(g.Key, parishName, parishCity, sortedRosaries);
                })
                .OrderBy(g => g.ParishName == unassignedParishName ? 1 : 0)
                .ThenBy(g => g.ParishName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }

        var parishesResult = await _parishService.AllParish();
        if (parishesResult.isSuccess && parishesResult.Data != null && parishesResult.Data.Count > 0)
        {
            var parishResults = await Task.WhenAll(parishesResult.Data.Select(async p =>
            {
                var rosaries = await _rosaryService.GetAvailableRosariesAsync(p.Id);
                return (Parish: p, Rosaries: rosaries ?? new List<RosaryInfo>());
            }));

            var groups = new List<ParishRosaryGroup>();
            var seenRosaryIds = new HashSet<int>();

            foreach (var entry in parishResults)
            {
                if (entry.Rosaries.Count == 0)
                {
                    continue;
                }

                var sortedRosaries = entry.Rosaries
                    .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();

                foreach (var rosary in sortedRosaries)
                {
                    seenRosaryIds.Add(rosary.Id);
                }

                string parishName = string.IsNullOrWhiteSpace(entry.Parish.Name)
                    ? unassignedParishName
                    : entry.Parish.Name.Trim();
                string? parishCity = string.IsNullOrWhiteSpace(entry.Parish.City)
                    ? null
                    : entry.Parish.City.Trim();

                groups.Add(new ParishRosaryGroup(entry.Parish.Id, parishName, parishCity, sortedRosaries));
            }

            groups = groups
                .OrderBy(g => g.ParishName == unassignedParishName ? 1 : 0)
                .ThenBy(g => g.ParishName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            var unassignedRosaries = rosaryInfos
                .Where(r => !seenRosaryIds.Contains(r.Id))
                .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            if (unassignedRosaries.Count > 0)
            {
                groups.Add(new ParishRosaryGroup(0, unassignedParishName, null, unassignedRosaries));
            }

            return groups;
        }

        if (rosaryInfos.Count > 0)
        {
            var sortedRosaries = rosaryInfos
                .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            return new List<ParishRosaryGroup>
            {
                new ParishRosaryGroup(0, "Wszystkie róże", null, sortedRosaries)
            };
        }

        return new List<ParishRosaryGroup>();
    }

    /// <summary>
    /// Tworzy rozwijany kafelek parafii zawierający nagłówek z nazwą parafii i liczbą róż oraz zagnieżdżoną listę kafelków róż z tej parafii.
    /// </summary>
    /// <param name="group">Dane parafii wraz z listą przypisanych do niej róż.</param>
    /// <returns>Gotowy kontener <see cref="Border"/> z obsługą rozwijania i zwijania listy róż.</returns>
    private Border CreateParishCard(ParishRosaryGroup group)
    {
        bool isExpanded = _expandedParishIds.Contains(group.ParishId);

        var border = new Border
        {
            Style = (Style)Application.Current.Resources["ListElement"],
            Padding = new Thickness(14, 12),
            Margin = new Thickness(10, 6)
        };

        var headerGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection(
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)),
            ColumnSpacing = 10
        };

        var parishNameLabel = new Label
        {
            Text = group.ParishName,
            FontAttributes = FontAttributes.Bold,
            FontSize = 16,
            LineBreakMode = LineBreakMode.WordWrap
        };

        string countText = FormatRosaryCount(group.Rosaries.Count);
        string subtitleText = string.IsNullOrWhiteSpace(group.ParishCity)
            ? countText
            : $"{group.ParishCity} • {countText}";

        var subtitleLabel = new Label
        {
            Text = subtitleText,
            FontSize = 12
        };
        subtitleLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");

        var headerTextStack = new VerticalStackLayout
        {
            Spacing = 2,
            VerticalOptions = LayoutOptions.Center,
            Children = { parishNameLabel, subtitleLabel }
        };
        Grid.SetColumn(headerTextStack, 0);

        var arrowImage = new Image
        {
            Source = "down_arrow.png",
            WidthRequest = 24,
            HeightRequest = 24,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.End,
            InputTransparent = true,
            Rotation = isExpanded ? 180 : 0
        };
        var tintBehavior = new IconTintColorBehavior();
        tintBehavior.SetBinding(IconTintColorBehavior.TintColorProperty, new Binding(nameof(Label.BackgroundColor), source: Ref));
        arrowImage.Behaviors.Add(tintBehavior);
        Grid.SetColumn(arrowImage, 1);

        headerGrid.Children.Add(headerTextStack);
        headerGrid.Children.Add(arrowImage);

        var rosariesPanel = new VerticalStackLayout
        {
            Spacing = 4,
            Padding = new Thickness(0, 4, 0, 0),
            IsVisible = isExpanded
        };
        rosariesPanel.Children.Add(new BoxView
        {
            HeightRequest = 1,
            Opacity = 0.35
        });

        foreach (var rosary in group.Rosaries)
        {
            var rosaryBorder = CreateRosaryCard(rosary.Name, rosary.Id);
            rosaryBorder.Margin = new Thickness(0, 4, 0, 0);
            rosariesPanel.Children.Add(rosaryBorder);
        }

        var headerTap = new TapGestureRecognizer();
        headerTap.Tapped += async (s, e) =>
        {
            bool expand = !rosariesPanel.IsVisible;
            rosariesPanel.IsVisible = expand;
            if (expand)
            {
                _expandedParishIds.Add(group.ParishId);
            }
            else
            {
                _expandedParishIds.Remove(group.ParishId);
            }

            await arrowImage.RotateToAsync(expand ? 180 : 0, 160, Easing.CubicInOut);
        };
        headerGrid.GestureRecognizers.Add(headerTap);

        border.Content = new VerticalStackLayout
        {
            Spacing = 8,
            Children = { headerGrid, rosariesPanel }
        };

        return border;
    }

    private static string FormatRosaryCount(int count)
    {
        if (count == 1)
        {
            return "1 róża";
        }

        int lastTwo = count % 100;
        int lastOne = count % 10;
        if (lastOne is >= 2 and <= 4 && lastTwo is < 12 or > 14)
        {
            return $"{count} róże";
        }

        return $"{count} róż";
    }

    /// <summary>
    /// Tworzy interaktywny kafelek reprezentujący pojedynczą różę różańcową na liście.
    /// W trybie wysyłania wiadomości dotknięcie kafelka przełącza jego zaznaczenie i kolor tła, natomiast w trybie zwykłym otwiera widok <c>MyRosaryGroup</c> z identyfikatorem róży oraz rolą użytkownika.
    /// </summary>
    /// <param name="rosary">Nazwa róży różańcowej wyświetlana na kafelku.</param>
    /// <param name="rosaryId">Unikalny identyfikator róży używany do zaznaczania lub nawigacji.</param>
    /// <returns>Gotowy obiekt <see cref="Border"/> z przypisaną nazwą róży oraz gestem dotknięcia.</returns>
    private Border CreateRosaryCard(string rosary, int rosaryId)
    {
        var colorPrimary = (Color)Application.Current.Resources["Primary"];
        var colorSecondary = (Color)Application.Current.Resources["Secondary"];

        var border = new Border
        {
            Style = (Style)Application.Current.Resources["ListElement"],
        };
        _rosaryCards.Add(border);
        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (s, e) =>
        {
            if (_isSend)
            {
                if (s is Border tappedBorder)
                {
                    if (_selectedRosaries.Contains(rosaryId))
                    {
                        _selectedRosaries.Remove(rosaryId);
                        tappedBorder.BackgroundColor = colorPrimary;
                    }
                    else
                    {
                        _selectedRosaries.Add(rosaryId);
                        tappedBorder.BackgroundColor = colorSecondary;
                    }
                }
            }
            else
            {
                var navigationParameter = new Dictionary<string, object>
                {
                    { "RosaryId", rosaryId.ToString() },
                    { "UserRole", _userRole }
                };
                await Shell.Current.GoToAsync("MyRosaryGroup", navigationParameter);
            }
        };
        border.GestureRecognizers.Add(tapGesture);

        var label = new Label
        {
            Text = rosary,
        };
        border.Content = label;

        return border;
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku włączającego lub wyłączającego tryb grupowego wysyłania wiadomości.
    /// Pokazuje bądź ukrywa panel opcji wysyłki (<c>SendOptionsGrid</c>), aktualizuje kolor przycisku i czyści podświetlenie kafelków przy wyjściu z trybu.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku przełączającego tryb wysyłania wiadomości.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia lub dotknięcia.</param>
    private void Send_Tapped(object sender, EventArgs e)
    {
        Color color;
        if (_isSend)
        {
            color = (Color)Application.Current.Resources["Primary"];
            ClearSelected();
        }
        else
        {
            color = (Color)Application.Current.Resources["Secondary"];
        }

        _isSend = !_isSend;
        SendOptionsGrid.IsVisible = !SendOptionsGrid.IsVisible;
        SendMessage.BackgroundColor = color;
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku zatwierdzającego wysyłkę wiadomości do ręcznie zaznaczonych róż na liście.
    /// Sprawdza, czy użytkownik zaznaczył co najmniej jedną różę, wysyła ogłoszenie i dopiero po zakończeniu czyści zaznaczenia.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku wysyłania do wybranych róż.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void ConfirmSend_Tapped(object sender, EventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        if (_selectedRosaries.Count == 0)
        {
            await DisplayAlertAsync("Brak zaznaczenia", "Zaznacz na liście co najmniej jedną różę, do której chcesz wysłać wiadomość.", "OK");
            return;
        }

        _isLoading = true;
        try
        {
            await SendMessagesAsync(_selectedRosaries.ToList());
            ClearSelected();
        }
        finally
        {
            _isLoading = false;
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku wysyłki wiadomości jednocześnie do wszystkich widocznych na liście róż różańcowych.
    /// Przekazuje kopię pełnego zbioru identyfikatorów <c>_allRosaries</c> do procedury tworzenia i rozsyłania komunikatu oraz czyści zaznaczenia.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku wysyłania wiadomości do wszystkich róż.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void SendToAll_Tapped(object sender, EventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        if (_allRosaries.Count == 0)
        {
            await DisplayAlertAsync("Brak róż", "Na liście nie ma żadnych róż, do których można wysłać wiadomość.", "OK");
            return;
        }

        _isLoading = true;
        try
        {
            await SendMessagesAsync(_allRosaries.ToList());
            ClearSelected();
        }
        finally
        {
            _isLoading = false;
        }
    }

    /// <summary>
    /// Otwiera okno modalne <see cref="NewMessagePopup"/> i po zatwierdzeniu treści rozsyła wiadomość kolejno do każdej róży ze wskazanej kolekcji.
    /// Dla grup, do których publikacja się powiodła, zbiera unikalne numery telefonów członków zewnętrznych i otwiera systemowy kompozytor SMS, a następnie prezentuje użytkownikowi podsumowanie wysyłki.
    /// </summary>
    /// <param name="rosaryIds">Kolekcja identyfikatorów róż różańcowych będących adresatami nowej wiadomości.</param>
    /// <returns>Zadanie asynchroniczne reprezentujące cały proces grupowej wysyłki wiadomości.</returns>
    private async Task SendMessagesAsync(IReadOnlyCollection<int> rosaryIds)
    {
        var popup = new NewMessagePopup(new RosaryMessage());
        var result = await this.ShowPopupAsync<RosaryMessage>(popup);

        if (result.WasDismissedByTappingOutsideOfPopup || result.Result == null || rosaryIds.Count == 0)
        {
            return;
        }

        if (string.IsNullOrEmpty(_authService.Token))
        {
            await DisplayAlertAsync("Brak sesji", "Zaloguj się ponownie, aby wysłać wiadomość.", "OK");
            return;
        }

        RosaryMessage message = result.Result;
        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);

        var nameClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "unique_name" || c.Type == ClaimTypes.Name);
        string userName = nameClaim?.Value ?? "Brak Imienia";
        message.AuthorName = userName;
        message.CreatedAt = DateTime.Now;

        int sentCount = 0;
        string? lastError = null;
        var perRosaryPhones = new List<(int RosaryId, string RosaryName, IEnumerable<string> Phones)>();

        foreach (var rosaryId in rosaryIds)
        {
            message.RosaryId = rosaryId;
            var sendResult = await _messagesService.NewMessageWithErrorAsync(message);
            if (sendResult.IsSuccess)
            {
                sentCount++;
                var phones = await _messagesService.getExternalNumbers(rosaryId);
                if (phones != null && phones.Count > 0)
                {
                    string rosaryName = _rosaryNamesById.TryGetValue(rosaryId, out var knownName)
                        ? knownName
                        : "Róża różańcowa";
                    perRosaryPhones.Add((rosaryId, rosaryName, phones));
                }
            }
            else
            {
                lastError = sendResult.ErrorMessage;
            }
        }

        string smsBody = $"{message.MessageTitle}: {message.MessageBody}";
        var smsSession = SmsBatchQueueStore.BuildSession(smsBody, perRosaryPhones);

        if (sentCount == rosaryIds.Count)
        {
            await DisplayAlertAsync("Wysłano", $"Wiadomość została wysłana do {sentCount} grup.", "OK");
        }
        else if (sentCount > 0)
        {
            await DisplayAlertAsync("Częściowy sukces", $"Wysłano do {sentCount} z {rosaryIds.Count} grup. Ostatni błąd: {lastError}", "OK");
        }
        else
        {
            await DisplayAlertAsync("Błąd wysyłania", lastError ?? "Nie udało się wysłać wiadomości do żadnej z wybranych grup.", "OK");
            return;
        }

        if (sentCount > 0 && smsSession.Batches.Count == 1)
        {
            try
            {
                var smsMessage = new SmsMessage(
                    smsSession.MessageText,
                    smsSession.Batches[0].PhoneNumbers.ToArray());
                await Sms.Default.ComposeAsync(smsMessage);
            }
            catch (FeatureNotSupportedException)
            {
                await DisplayAlertAsync("Informacja", "Wiadomość w aplikacji została zapisana, ale SMS nie jest obsługiwany na tym urządzeniu.", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlertAsync("Błąd SMS", $"Wiadomość w aplikacji została zapisana, ale nie udało się otworzyć SMS: {ex.Message}", "OK");
            }
        }
        else if (sentCount > 0 && smsSession.Batches.Count > 1)
        {
            SmsBatchQueueStore.Save(smsSession);
            await this.ShowPopupAsync(new SmsBatchQueuePopup(smsSession));
            UpdateResumeSmsBanner(SendMessage.IsVisible);
        }
    }

    private void UpdateResumeSmsBanner(bool canSend)
    {
        if (!canSend)
        {
            ResumeSmsQueueButton.IsVisible = false;
            return;
        }

        var saved = SmsBatchQueueStore.Load();
        if (saved != null && saved.PendingCount > 0)
        {
            ResumeSmsQueueLabel.Text = $"Wznów wysyłkę SMS (pozostało: {saved.PendingCount} z {saved.Batches.Count})";
            ResumeSmsQueueButton.IsVisible = true;
        }
        else
        {
            ResumeSmsQueueButton.IsVisible = false;
        }
    }

    private async void LeaderChat_Tapped(object sender, TappedEventArgs e)
    {
        if (_userRole != 0 && _userRole != 1)
        {
            return;
        }

        await Shell.Current.GoToAsync("LeaderChat");
    }

    private async void ResumeSmsQueue_Tapped(object sender, TappedEventArgs e)
    {
        var saved = SmsBatchQueueStore.Load();
        if (saved == null || saved.PendingCount == 0)
        {
            SmsBatchQueueStore.Clear();
            UpdateResumeSmsBanner(SendMessage.IsVisible);
            return;
        }

        await this.ShowPopupAsync(new SmsBatchQueuePopup(saved));
        UpdateResumeSmsBanner(SendMessage.IsVisible);
    }

    /// <summary>
    /// Czyści zbiór zaznaczonych identyfikatorów róż oraz przywraca wszystkim kafelkom w kontenerze <c>RosariesContainer</c> podstawowy kolor tła z zasobu <c>Primary</c>.
    /// Stosowana przy wyłączaniu trybu zaznaczania oraz po zakończeniu wysyłki wiadomości grupowej.
    /// </summary>
    private void ClearSelected()
    {
        _selectedRosaries.Clear();
        var colorPrimary = (Color)Application.Current.Resources["Primary"];
        foreach (var border in _rosaryCards)
        {
            border.BackgroundColor = colorPrimary;
        }
    }
}
