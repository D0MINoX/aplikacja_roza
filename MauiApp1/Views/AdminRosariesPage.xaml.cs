using CommunityToolkit.Maui.Behaviors;
using MauiApp1.Models;
using MauiApp1.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Strona administracyjna prezentująca listę róż różańcowych podlegających zalogowanemu administratorowi lub zelatorowi.
/// Dla administratora grupuje róże w rozwijane sekcje według parafii (analogicznie do listy róż przy wysyłaniu wiadomości),
/// umożliwiając wybór konkretnej róży i przejście do zarządzania jej członkami.
/// </summary>
public partial class AdminRosariesPage : ContentPage
{
    private readonly AuthService _authService;
    private readonly RosaryService _rosaryService;
    private readonly ParishService _parishService;
    private readonly HashSet<int> _expandedParishIds = new();

    private sealed record ParishRosaryGroup(int ParishId, string ParishName, string? ParishCity, List<RosaryInfo> Rosaries);

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="AdminRosariesPage"/> oraz jej elementy wizualne.
    /// Przypisuje wstrzyknięte serwisy uwierzytelniania, róż różańcowych oraz parafii wykorzystywane przy odświeżaniu listy.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania dostarczający token JWT bieżącego użytkownika.</param>
    /// <param name="rosaryService">Serwis komunikacji z API służący do pobierania listy róż różańcowych.</param>
    /// <param name="parishService">Serwis parafii służący do pobrania listy parafii lub parafii głównego zelatora.</param>
    public AdminRosariesPage(AuthService authService, RosaryService rosaryService, ParishService parishService)
    {
        InitializeComponent();
        _authService = authService;
        _rosaryService = rosaryService;
        _parishService = parishService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy każdym wyświetleniu strony wyboru róży.
    /// Odświeża listę róż różańcowych zgodnie z zakresem uprawnień roli użytkownika.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RosariesShowAsync();
    }

    /// <summary>
    /// Odczytuje identyfikator oraz rolę zalogowanego użytkownika z tokenu JWT i pobiera odpowiednią listę róż różańcowych
    /// (wszystkie róże pogrupowane według parafii dla administratora, róże parafialne dla głównego zelatora, przypisane róże dla zelatora).
    /// Następnie w głównym wątku interfejsu wypełnia kontener <c>RosariesContainer</c> kafelkami lub komunikatem o braku róż.
    /// </summary>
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
        int userRole = int.TryParse(roleClaim?.Value, out int parsedRole) ? parsedRole : 4;

        if (idClaim != null && int.TryParse(idClaim.Value, out int userId))
        {
            if (userRole == 0)
            {
                var parishGroups = await LoadAdminRosariesByParishAsync();

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    RosariesContainer.BatchBegin();
                    try
                    {
                        RosariesContainer.Children.Clear();

                        if (parishGroups.Count == 0)
                        {
                            RosariesContainer.Children.Add(CreateEmptyStateLabel());
                            return;
                        }

                        foreach (var group in parishGroups)
                        {
                            try
                            {
                                var parishBorder = CreateParishCard(group);
                                RosariesContainer.Children.Add(parishBorder);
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
            if (userRole == 1)
            {
                var parish = await _parishService.GetUserParish(userId);
                if (parish.isSuccess && parish.Data != null && parish.Data.Id > 0)
                {
                    rosaryInfos = await _rosaryService.GetAvailableRosariesAsync(parish.Data.Id) ?? new List<RosaryInfo>();
                }
            }
            else
            {
                rosaryInfos = await _rosaryService.GetUserRosariesAsync(userId) ?? new List<RosaryInfo>();
            }

            rosaryInfos = rosaryInfos
                .OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            MainThread.BeginInvokeOnMainThread(() =>
            {
                RosariesContainer.BatchBegin();
                try
                {
                    RosariesContainer.Children.Clear();

                    if (rosaryInfos.Count == 0)
                    {
                        RosariesContainer.Children.Add(CreateEmptyStateLabel());
                        return;
                    }

                    foreach (var rosary in rosaryInfos)
                    {
                        try
                        {
                            var border = CreateRosaryCard(rosary.Name, rosary.Id);
                            RosariesContainer.Children.Add(border);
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
    /// Jeśli API zwraca <c>ParishId</c> bezpośrednio w liście wszystkich róż, grupuje je lokalnie;
    /// w przeciwnym razie wykorzystuje listę parafii oraz róże przypisane do każdej z nich.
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

    private static Label CreateEmptyStateLabel()
    {
        var label = new Label
        {
            Text = "Brak róż różańcowych w Twoim zakresie zarządzania.",
            HorizontalTextAlignment = TextAlignment.Center,
            Margin = new Thickness(20, 30)
        };
        label.SetDynamicResource(Label.TextColorProperty, "FadedText");
        return label;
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
            Style = (Style)Application.Current!.Resources["ListElement"],
            Padding = new Thickness(14, 12),
            Margin = new Thickness(4, 4)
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
    /// Tworzy ostylowany zgodnie z aktywnym motywem kafelek interfejsu reprezentujący pojedynczą różę różańcową.
    /// Podpina rozpoznawanie gestu dotknięcia, które nawiguje użytkownika do widoku <c>RosaryMenagement</c> z przekazanym identyfikatorem wybranej róży.
    /// </summary>
    /// <param name="rosary">Wyświetlana nazwa róży różańcowej umieszczana w etykiecie kafelka.</param>
    /// <param name="rosaryId">Unikalny identyfikator róży przekazywany jako parametr nawigacji po dotknięciu kafelka.</param>
    /// <returns>Gotowy obiekt <see cref="Border"/> zawierający nazwę róży oraz obsługę gestu nawigacji.</returns>
    private Border CreateRosaryCard(string rosary, int rosaryId)
    {
        var border = new Border
        {
            Style = (Style)Application.Current!.Resources["ListElement"]
        };

        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (s, e) =>
        {
            var navigationParameter = new Dictionary<string, object>
            {
                { "RosaryId", rosaryId }
            };
            await Shell.Current.GoToAsync("RosaryMenagement", navigationParameter);
        };
        border.GestureRecognizers.Add(tapGesture);

        var label = new Label
        {
            Text = rosary
        };
        border.Content = label;

        return border;
    }
}
