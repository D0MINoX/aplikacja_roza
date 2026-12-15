using MauiApp1.Services;
using Microsoft.Maui.Controls.Shapes;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Strona głównego panelu administracyjnego z adaptacyjnym układem dopasowanym do urządzenia i szerokości okna.
/// Na urządzeniach mobilnych wyświetla dwukolumnową siatkę kafelków, natomiast na ekranach desktopowych prezentuje dashboard z podsumowaniem statystyk (KPI) i pogrupowanymi sekcjami modułów.
/// Zakres widocznych na ekranie narzędzi jest dynamicznie filtrowany na podstawie roli odczytanej z tokenu JWT.
/// </summary>
public partial class AdminPage : ContentPage
{
    private const double DesktopBreakpointWidth = 720;
    private const double WideDesktopBreakpointWidth = 1040;
    private static readonly PathGeometryConverter GeometryConverter = new();

    private readonly AuthService _authService;
    private readonly RosaryService _rosaryService;
    private readonly ParishService _parishService;
    private readonly ErrorService _errorService;

    private int UserRole { get; set; } = 4;
    private int UserId { get; set; }
    private string UserDisplayName { get; set; } = string.Empty;
    private bool? _lastIsDesktopLayout;
    private int _lastDesktopColumns;
    private int _lastBuiltRole = -1;

    /// <summary>
    /// Reprezentuje definicję pojedynczego modułu panelu administracyjnego wyświetlanego w układzie kafelkowym oraz desktopowym.
    /// </summary>
    /// <param name="Title">Wyświetlana nazwa modułu.</param>
    /// <param name="Subtitle">Krótki opis funkcji dostępnych po otwarciu modułu.</param>
    /// <param name="Section">Nazwa kategorii sekcji na widoku desktopowym.</param>
    /// <param name="IconPathData">Geometria wektorowa SVG (24×24) rysowana jako ikona modułu.</param>
    /// <param name="MaxAllowedRole">Maksymalny numer roli uprawnionej do zobaczenia modułu (0 = Admin, 1 = Główny Zelator, 2 = Zelator).</param>
    /// <param name="OnTap">Akcja asynchroniczna wykonywana po kliknięciu modułu.</param>
    private sealed record AdminModuleDefinition(
        string Title,
        string Subtitle,
        string Section,
        string IconPathData,
        int MaxAllowedRole,
        Func<Task> OnTap);

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="AdminPage"/> oraz zapisuje referencje do serwisów wymaganych do autoryzacji i statystyk dashboardu.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania przechowujący aktualny token JWT zalogowanego użytkownika.</param>
    /// <param name="rosaryService">Serwis pobierający listy róż różańcowych na potrzeby statystyk dashboardu.</param>
    /// <param name="parishService">Serwis pobierający dane o parafiach na potrzeby statystyk dashboardu.</param>
    /// <param name="errorService">Serwis pobierający zgłoszenia błędów dla statystyk administratora.</param>
    public AdminPage(
        AuthService authService,
        RosaryService rosaryService,
        ParishService parishService,
        ErrorService errorService)
    {
        _authService = authService;
        _rosaryService = rosaryService;
        _parishService = parishService;
        _errorService = errorService;
        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy każdym wyświetleniu panelu administracyjnego.
    /// Dekoduje bieżący token JWT, aktualizuje nagłówek z rolą użytkownika, przebudowuje dostępne moduły dla aktualnego układu (Mobile/Desktop) oraz ładuje statystyki KPI.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        DecodeToken();
        UpdateHeaderMetadata();
        ApplyResponsiveLayout(forceRebuild: true);
        await LoadDashboardStatsAsync();
    }

    /// <summary>
    /// Reaguje na zmianę rozmiaru okna aplikacji (np. obrót ekranu lub zmianę szerokości okna na Windows),
    /// płynnie przełączając panel pomiędzy mobilną siatką 2-kolumnową a układem desktopowego dashboardu.
    /// </summary>
    /// <param name="width">Nowa szerokość strony w jednostkach niezależnych od urządzenia.</param>
    /// <param name="height">Nowa wysokość strony w jednostkach niezależnych od urządzenia.</param>
    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width > 0)
        {
            ApplyResponsiveLayout(forceRebuild: false);
        }
    }

    /// <summary>
    /// Odczytuje i parsuje token JWT przechowywany w <see cref="AuthService"/>.
    /// Wyodrębnia z oświadczeń (claims) identyfikator użytkownika, jego wyświetlaną nazwę oraz rolę systemową.
    /// </summary>
    private void DecodeToken()
    {
        if (string.IsNullOrEmpty(_authService.Token))
        {
            UserRole = 4;
            UserId = 0;
            UserDisplayName = string.Empty;
            return;
        }

        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);

        var roleClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        UserRole = int.TryParse(roleClaim?.Value, out int parsedRole) ? parsedRole : 4;

        var idClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
        UserId = int.TryParse(idClaim?.Value, out int parsedId) ? parsedId : 0;

        var nameClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "unique_name" || c.Type == ClaimTypes.Name);
        UserDisplayName = nameClaim?.Value ?? string.Empty;
    }

    /// <summary>
    /// Aktualizuje teksty nagłówka strony (powitanie zalogowanego użytkownika oraz etykietę roli) zgodnie ze zdekodowanym tokenem JWT.
    /// </summary>
    private void UpdateHeaderMetadata()
    {
        RoleBadgeLabel.Text = UserRole switch
        {
            0 => "Administrator",
            1 => "Główny Zelator",
            2 => "Zelator Róży",
            _ => "Brak dostępu"
        };

        UserGreetingLabel.Text = string.IsNullOrWhiteSpace(UserDisplayName)
            ? "Zarządzanie różami i ustawieniami"
            : $"Zalogowano jako {UserDisplayName}";
    }

    /// <summary>
    /// Określa, czy panel powinien pracować w trybie desktopowego dashboardu (2- lub 3-kolumnowego zależnie od szerokości) czy mobilnej siatki kafelków,
    /// i w razie zmiany trybu, liczby kolumn lub roli przebudowuje kafelki i sekcje z zachowaniem pełnej zgodności z bieżącym motywem.
    /// </summary>
    /// <param name="forceRebuild">Wymusza ponowne zbudowanie zawartości kontenerów nawet bez zmiany punktu przerwania szerokości.</param>
    private void ApplyResponsiveLayout(bool forceRebuild)
    {
        bool isDesktop = Width > 0
            ? Width >= DesktopBreakpointWidth
            : DeviceInfo.Current.Idiom == DeviceIdiom.Desktop;

        int desktopColumns = isDesktop
            ? (Width <= 0 || Width >= WideDesktopBreakpointWidth ? 3 : 2)
            : 0;

        if (!forceRebuild
            && _lastIsDesktopLayout == isDesktop
            && _lastDesktopColumns == desktopColumns
            && _lastBuiltRole == UserRole)
        {
            return;
        }

        _lastIsDesktopLayout = isDesktop;
        _lastDesktopColumns = desktopColumns;
        _lastBuiltRole = UserRole;

        MobileContainer.IsVisible = !isDesktop;
        DesktopContainer.IsVisible = isDesktop;
        MobileBottomMenu.IsVisible = !isDesktop;

        var allowedModules = GetModulesForCurrentRole();
        MobileModulesCountLabel.Text = allowedModules.Count.ToString();
        MobileSummarySubtitle.Text = allowedModules.Count == 1
            ? "Dostępny 1 moduł zarządzania"
            : $"Dostępne moduły zarządzania: {allowedModules.Count}";

        if (isDesktop)
        {
            BuildDesktopDashboard(allowedModules, desktopColumns);
        }
        else
        {
            BuildMobileTileGrid(allowedModules);
        }
    }

    /// <summary>
    /// Zwraca listę modułów panelu administracyjnego przefiltrowaną pod kątem uprawnień roli bieżącego użytkownika.
    /// </summary>
    /// <returns>Uporządkowana kolekcja definicji <see cref="AdminModuleDefinition"/> dostępnych dla zalogowanego użytkownika.</returns>
    private List<AdminModuleDefinition> GetModulesForCurrentRole()
    {
        var allModules = new List<AdminModuleDefinition>
        {
            new(
                Title: "Zarządzaj różą",
                Subtitle: "Weryfikuj członków, edytuj nazwę lub usuń różę",
                Section: "Róże i Parafie",
                IconPathData: "M12,4 C9.5,4 7.5,6 7.5,8.5 C7.5,11 9.5,13 12,13 C14.5,13 16.5,11 16.5,8.5 C16.5,6 14.5,4 12,4 Z M4,20 C4,16.5 7.5,14.5 12,14.5 C16.5,14.5 20,16.5 20,20",
                MaxAllowedRole: 2,
                OnTap: OpenRosaryManagementAsync),
            new(
                Title: "Dodaj różę",
                Subtitle: "Utwórz nową różę i przypisz zelatora",
                Section: "Róże i Parafie",
                IconPathData: "M12,5 L12,19 M5,12 L19,12 M12,2 A10,10 0 1,0 12.01,2 Z",
                MaxAllowedRole: 1,
                OnTap: OpenRosaryAddAsync),
            new(
                Title: "Parafie",
                Subtitle: "Dodawaj, edytuj i usuwaj parafie w systemie",
                Section: "Róże i Parafie",
                IconPathData: "M12,3 L12,7 M10,5 L14,5 M5,21 L5,11 L12,7 L19,11 L19,21 Z M10,21 L10,15 L14,15 L14,21",
                MaxAllowedRole: 0,
                OnTap: OpenParishAddAsync),
            new(
                Title: "Intencje parafialne",
                Subtitle: "Wpisuj i aktualizuj intencje dla swojej parafii",
                Section: "Róże i Parafie",
                IconPathData: "M5,4 L19,4 C20,4 20,5 20,6 L20,19 L12,16 L4,19 L4,6 C4,5 4,4 5,4 Z M9,9 L15,9 M9,12 L13,12",
                MaxAllowedRole: 1,
                OnTap: OpenParishIntentionsAsync),
            new(
                Title: "Uprawnienia użytkowników",
                Subtitle: "Nadawaj role oraz prawo wysyłki wiadomości",
                Section: "Użytkownicy i Komunikacja",
                IconPathData: "M12,3 L5,6 L5,12 C5,16.5 8,19.8 12,21 C16,19.8 19,16.5 19,12 L19,6 Z M9,12 L11,14 L15,10",
                MaxAllowedRole: 1,
                OnTap: OpenChangePrivilegesAsync),
            new(
                Title: "Zewnętrzne numery",
                Subtitle: "Zarządzaj listą numerów SMS dla róż",
                Section: "Użytkownicy i Komunikacja",
                IconPathData: "M6,3 L10,3 L11.5,7.5 L9,9.5 C10.2,12 12,13.8 14.5,15 L16.5,12.5 L21,14 L21,18 C21,19.7 19.7,21 18,21 C10.3,21 3,13.7 3,6 C3,4.3 4.3,3 6,3 Z",
                MaxAllowedRole: 2,
                OnTap: OpenExternalNumbersAsync),
            new(
                Title: "Rejestr zgód",
                Subtitle: "Przeglądaj zaakceptowane regulaminy",
                Section: "Użytkownicy i Komunikacja",
                IconPathData: "M6,3 L15,3 L19,7 L19,21 L6,21 Z M15,3 L15,7 L19,7 M9,13 L11,15 L16,10",
                MaxAllowedRole: 0,
                OnTap: OpenAgreementsAsync),
            new(
                Title: "Dodawanie rozważań",
                Subtitle: "Publikuj i edytuj rozważania różańcowe",
                Section: "Treści i System",
                IconPathData: "M4,5 C6,4 9,4 12,6 C15,4 18,4 20,5 L20,19 C18,18 15,18 12,20 C9,18 6,18 4,19 Z M12,6 L12,20",
                MaxAllowedRole: 0,
                OnTap: OpenMeditationAddAsync),
            new(
                Title: "Intencje papieskie",
                Subtitle: "Publikuj i edytuj intencje papieskie dla wszystkich",
                Section: "Treści i System",
                IconPathData: "M12,2 L12,8 M9,5 L15,5 M6,10 L18,10 L19,21 L5,21 Z M9,14 L15,14 M9,17 L13,17",
                MaxAllowedRole: 0,
                OnTap: OpenPapalIntentionsAsync),
            new(
                Title: "Nagrania audio tajemnic",
                Subtitle: "Wgrywaj i podmieniaj pliki MP3 tajemnic",
                Section: "Treści i System",
                IconPathData: "M9,18 A3,3 0 1,1 9,12 A3,3 0 1,1 9,18 Z M12,15 L12,5 L20,3 L20,13 M20,16 A3,3 0 1,1 20,10 A3,3 0 1,1 20,16 Z",
                MaxAllowedRole: 0,
                OnTap: OpenMeditationAudioUploadAsync),
            new(
                Title: "Zgłoszone błędy",
                Subtitle: "Przeglądaj raporty i aktualizuj statusy",
                Section: "Treści i System",
                IconPathData: "M12,3 L21,19 L3,19 Z M12,9 L12,13.5 M12,16.5 L12,17",
                MaxAllowedRole: 0,
                OnTap: OpenErrorReportsAsync)
        };

        return allModules.Where(m => UserRole <= m.MaxAllowedRole).ToList();
    }

    /// <summary>
    /// Wypełnia mobilną dwukolumnową siatkę <c>MobileTilesGrid</c> kafelkami dostępnych modułów bez pozostawiania pustych miejsc po ukrytych opcjach.
    /// </summary>
    /// <param name="modules">Lista modułów dozwolonych dla roli bieżącego użytkownika.</param>
    private void BuildMobileTileGrid(List<AdminModuleDefinition> modules)
    {
        MobileTilesGrid.Children.Clear();
        MobileTilesGrid.RowDefinitions.Clear();

        int rowCount = (int)Math.Ceiling(modules.Count / 2.0);
        for (int r = 0; r < rowCount; r++)
        {
            MobileTilesGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }

        for (int i = 0; i < modules.Count; i++)
        {
            var tile = CreateMobileTile(modules[i]);
            int row = i / 2;
            int col = i % 2;

            // Jeżeli ostatni kafelek jest sam w rzędzie, rozciągamy go na obie kolumny dla symetrii.
            if (i == modules.Count - 1 && modules.Count % 2 == 1)
            {
                Grid.SetColumnSpan(tile, 2);
            }

            MobileTilesGrid.Add(tile, col, row);
        }
    }

    /// <summary>
    /// Buduje pogrupowane tematycznie sekcje desktopowego dashboardu wewnątrz <c>DesktopSectionsContainer</c> w siatce 2- lub 3-kolumnowej na pełną szerokość kontenera.
    /// Sekcje, w których bieżąca rola nie ma żadnych modułów, są automatycznie pomijane.
    /// </summary>
    /// <param name="modules">Lista modułów dozwolonych dla roli bieżącego użytkownika.</param>
    /// <param name="columnsCount">Docelowa liczba kolumn w sekcji (2 dla średnich okien, 3 dla szerokich ekranów desktopowych).</param>
    private void BuildDesktopDashboard(List<AdminModuleDefinition> modules, int columnsCount)
    {
        DesktopSectionsContainer.Children.Clear();

        var grouped = modules.GroupBy(m => m.Section);
        foreach (var group in grouped)
        {
            var items = group.ToList();
            int effectiveColumns = Math.Max(1, Math.Min(columnsCount, items.Count));

            var sectionStack = new VerticalStackLayout
            {
                HorizontalOptions = LayoutOptions.Fill,
                Spacing = 12
            };

            var sectionHeader = new Label
            {
                Text = group.Key,
                FontSize = 17,
                FontAttributes = FontAttributes.Bold
            };
            sectionHeader.SetDynamicResource(Label.TextColorProperty, "Text");
            sectionStack.Add(sectionHeader);

            var colDefs = new ColumnDefinitionCollection();
            for (int c = 0; c < effectiveColumns; c++)
            {
                colDefs.Add(new ColumnDefinition(GridLength.Star));
            }

            var cardsGrid = new Grid
            {
                HorizontalOptions = LayoutOptions.Fill,
                ColumnDefinitions = colDefs,
                ColumnSpacing = 18,
                RowSpacing = 16
            };

            int rowCount = (int)Math.Ceiling(items.Count / (double)effectiveColumns);
            for (int r = 0; r < rowCount; r++)
            {
                cardsGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            }

            for (int i = 0; i < items.Count; i++)
            {
                var card = CreateDesktopCard(items[i]);
                cardsGrid.Add(card, i % effectiveColumns, i / effectiveColumns);
            }

            sectionStack.Add(cardsGrid);
            DesktopSectionsContainer.Add(sectionStack);
        }
    }

    /// <summary>
    /// Tworzy pojedynczy kafelek mobilny (pionowy) z wektorową ikoną w okrągłej oprawie, tytułem oraz krótkim opisem funkcji.
    /// Wszystkie kolory są wiązane przez <c>DynamicResource</c>, zapewniając kompatybilność ze wszystkimi motywami aplikacji.
    /// </summary>
    /// <param name="module">Definicja modułu panelu administracyjnego.</param>
    /// <returns>Gotowa kontrolka <see cref="Border"/> z podpiętym gestem nawigacji.</returns>
    private Border CreateMobileTile(AdminModuleDefinition module)
    {
        var tile = new Border
        {
            StrokeThickness = 1,
            Padding = new Thickness(14, 16),
            MinimumHeightRequest = 146,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) }
        };
        tile.SetDynamicResource(Border.BackgroundColorProperty, "Primary");
        tile.SetDynamicResource(Border.StrokeProperty, "Accent");
        tile.Shadow = CreateCardShadow();

        var iconBadge = CreateIconBadge(module.IconPathData, badgeSize: 46, iconSize: 22);

        var titleLabel = new Label
        {
            Text = module.Title,
            FontSize = 15,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.WordWrap
        };
        titleLabel.SetDynamicResource(Label.TextColorProperty, "Text");

        var subtitleLabel = new Label
        {
            Text = module.Subtitle,
            FontSize = 12,
            LineBreakMode = LineBreakMode.WordWrap
        };
        subtitleLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");

        var contentStack = new VerticalStackLayout
        {
            Spacing = 8,
            Children = { iconBadge, titleLabel, subtitleLabel }
        };

        tile.Content = contentStack;
        AttachTapHandler(tile, module.OnTap);
        return tile;
    }

    /// <summary>
    /// Tworzy szeroką kartę desktopową (poziomą) z wektorową ikoną, tytułem, opisem oraz wskaźnikiem przejścia po prawej stronie.
    /// </summary>
    /// <param name="module">Definicja modułu panelu administracyjnego.</param>
    /// <returns>Gotowa kontrolka <see cref="Border"/> przeznaczona dla siatki sekcji dashboardu.</returns>
    private Border CreateDesktopCard(AdminModuleDefinition module)
    {
        var card = new Border
        {
            HorizontalOptions = LayoutOptions.Fill,
            MinimumHeightRequest = 96,
            StrokeThickness = 1,
            Padding = new Thickness(20, 18),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(16) }
        };
        card.SetDynamicResource(Border.BackgroundColorProperty, "Primary");
        card.SetDynamicResource(Border.StrokeProperty, "Accent");
        card.Shadow = CreateCardShadow();

        var grid = new Grid
        {
            HorizontalOptions = LayoutOptions.Fill,
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 16
        };

        var iconBadge = CreateIconBadge(module.IconPathData, badgeSize: 50, iconSize: 24);
        iconBadge.VerticalOptions = LayoutOptions.Center;

        var titleLabel = new Label
        {
            Text = module.Title,
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.WordWrap
        };
        titleLabel.SetDynamicResource(Label.TextColorProperty, "Text");

        var subtitleLabel = new Label
        {
            Text = module.Subtitle,
            FontSize = 13,
            LineBreakMode = LineBreakMode.WordWrap
        };
        subtitleLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");

        var textStack = new VerticalStackLayout
        {
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center,
            Spacing = 3,
            Children = { titleLabel, subtitleLabel }
        };

        var chevron = new Microsoft.Maui.Controls.Shapes.Path
        {
            Data = GeometryConverter.ConvertFromInvariantString("M 9,5 L 16,12 L 9,19") as Geometry,
            StrokeThickness = 1.8,
            StrokeLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            WidthRequest = 18,
            HeightRequest = 18,
            Aspect = Stretch.Uniform,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };
        chevron.SetDynamicResource(Microsoft.Maui.Controls.Shapes.Path.StrokeProperty, "FadedText");

        grid.Add(iconBadge, 0, 0);
        grid.Add(textStack, 1, 0);
        grid.Add(chevron, 2, 0);

        card.Content = grid;
        AttachTapHandler(card, module.OnTap);
        return card;
    }

    /// <summary>
    /// Tworzy okrągłą oprawę ikony wektorowej SVG dopasowaną kolorystycznie do aktywnego motywu aplikacji
    /// z wysokim kontrastem ikony (<c>TextOnSecondary</c>) względem tła <c>Secondary</c>.
    /// </summary>
    /// <param name="pathData">Dane ścieżki wektorowej w układzie 24×24.</param>
    /// <param name="badgeSize">Średnica okrągłego tła oprawy w pikselach logicznych.</param>
    /// <param name="iconSize">Rozmiar samej ikony wektorowej wewnątrz oprawy.</param>
    /// <returns>Gotowy kontener <see cref="Border"/> z osadzoną ikoną wektorową.</returns>
    private static Border CreateIconBadge(string pathData, double badgeSize, double iconSize)
    {
        var badge = new Border
        {
            WidthRequest = badgeSize,
            HeightRequest = badgeSize,
            StrokeThickness = 0,
            HorizontalOptions = LayoutOptions.Start,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(badgeSize / 2) }
        };
        badge.SetDynamicResource(Border.BackgroundColorProperty, "Secondary");

        Color iconStroke = Application.Current?.Resources.TryGetValue("TextOnSecondary", out object? val) == true && val is Color c
            ? c
            : Color.FromArgb("#1F1F1F");

        var iconPath = new Microsoft.Maui.Controls.Shapes.Path
        {
            Data = GeometryConverter.ConvertFromInvariantString(pathData) as Geometry,
            Stroke = new SolidColorBrush(iconStroke),
            StrokeThickness = 1.9,
            StrokeLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            WidthRequest = iconSize,
            HeightRequest = iconSize,
            Aspect = Stretch.Uniform,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };

        badge.Content = iconPath;
        return badge;
    }

    /// <summary>
    /// Tworzy delikatny cień karty panelu administracyjnego oparty na zasobie koloru <c>Secondary</c> z bieżącego motywu.
    /// </summary>
    /// <returns>Skonfigurowany obiekt <see cref="Shadow"/> dla kafelka lub karty dashboardu.</returns>
    private static Shadow CreateCardShadow()
    {
        var shadow = new Shadow
        {
            Offset = new Point(0, 3),
            Radius = 12,
            Opacity = 0.55f
        };
        shadow.SetDynamicResource(Shadow.BrushProperty, "Secondary");
        return shadow;
    }

    /// <summary>
    /// Podpina gest dotknięcia do kafelka lub karty z subtelną animacją reakcji wizualnej przed uruchomieniem docelowej nawigacji.
    /// </summary>
    /// <param name="target">Kontrolka wizualna, do której ma zostać przypisany gest.</param>
    /// <param name="action">Asynchroniczna funkcja nawigacji wywoływana po dotknięciu karty.</param>
    private static void AttachTapHandler(Border target, Func<Task> action)
    {
        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (s, e) =>
        {
            await target.ScaleToAsync(0.98, 60, Easing.CubicOut);
            await target.ScaleToAsync(1.0, 60, Easing.CubicIn);
            await action();
        };
        target.GestureRecognizers.Add(tapGesture);
    }

    /// <summary>
    /// Asynchronicznie pobiera statystyki podsumowujące dla paska KPI w trybie desktopowym, dostosowane do zakresu uprawnień bieżącej roli.
    /// W razie błędów sieciowych bezpiecznie pozostawia symbol zastępczy bez przerywania działania panelu.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące odświeżenie kart KPI.</returns>
    private async Task LoadDashboardStatsAsync()
    {
        try
        {
            int allowedCount = GetModulesForCurrentRole().Count;

            if (UserRole == 0)
            {
                KpiFirstTitleLabel.Text = "Róże różańcowe";
                KpiFirstHintLabel.Text = "Wszystkie w systemie";
                KpiSecondTitleLabel.Text = "Parafie";
                KpiSecondHintLabel.Text = "Aktywne w aplikacji";
                KpiThirdTitleLabel.Text = "Zgłoszone błędy";
                KpiThirdHintLabel.Text = "Wszystkie raporty użytkowników";

                var rosariesTask = _rosaryService.GetAllRosariesAsync();
                var parishesTask = _parishService.AllParish();
                var errorsTask = _errorService.GetAllErrorsAsync();

                await Task.WhenAll(rosariesTask, parishesTask, errorsTask);

                KpiFirstValueLabel.Text = rosariesTask.Result.Count.ToString();
                KpiSecondValueLabel.Text = parishesTask.Result.isSuccess && parishesTask.Result.Data != null
                    ? parishesTask.Result.Data.Count.ToString()
                    : "—";

                if (errorsTask.Result.isSuccess && errorsTask.Result.Data != null)
                {
                    int openErrors = errorsTask.Result.Data.Count(e =>
                        !string.Equals(e.Status, "Zamknięte", StringComparison.OrdinalIgnoreCase));
                    KpiThirdValueLabel.Text = openErrors.ToString();
                    KpiThirdHintLabel.Text = $"Otwarte (łącznie {errorsTask.Result.Data.Count})";
                }
                else
                {
                    KpiThirdValueLabel.Text = "—";
                }
            }
            else if (UserRole == 1)
            {
                KpiFirstTitleLabel.Text = "Róże w parafii";
                KpiFirstHintLabel.Text = "Pod Twoją opieką";
                KpiSecondTitleLabel.Text = "Twoja parafia";
                KpiSecondHintLabel.Text = "Przypisana parafia";
                KpiThirdTitleLabel.Text = "Dostępne moduły";
                KpiThirdValueLabel.Text = allowedCount.ToString();
                KpiThirdHintLabel.Text = "Narzędzia Głównego Zelatora";

                var parishResult = await _parishService.GetUserParish(UserId);
                if (parishResult.isSuccess && parishResult.Data != null && parishResult.Data.Id > 0)
                {
                    KpiSecondValueLabel.Text = parishResult.Data.Name;
                    var parishRosaries = await _rosaryService.GetAvailableRosariesAsync(parishResult.Data.Id);
                    KpiFirstValueLabel.Text = parishRosaries.Count.ToString();
                }
                else
                {
                    KpiFirstValueLabel.Text = "0";
                    KpiSecondValueLabel.Text = "Nieprzypisana";
                }
            }
            else if (UserRole == 2)
            {
                KpiFirstTitleLabel.Text = "Twoje róże";
                KpiFirstHintLabel.Text = "Zatwierdzone grupy";
                KpiSecondTitleLabel.Text = "Twoja parafia";
                KpiSecondHintLabel.Text = "Przypisana parafia";
                KpiThirdTitleLabel.Text = "Dostępne moduły";
                KpiThirdValueLabel.Text = allowedCount.ToString();
                KpiThirdHintLabel.Text = "Narzędzia Zelatora Róży";

                var userRosariesTask = _rosaryService.GetUserRosariesAsync(UserId);
                var userParishTask = _parishService.GetUserParish(UserId);
                await Task.WhenAll(userRosariesTask, userParishTask);

                KpiFirstValueLabel.Text = userRosariesTask.Result.Count.ToString();
                KpiSecondValueLabel.Text = userParishTask.Result.isSuccess && userParishTask.Result.Data != null && userParishTask.Result.Data.Id > 0
                    ? userParishTask.Result.Data.Name
                    : "Nieprzypisana";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Błąd ładowania statystyk panelu: {ex.Message}");
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku powrotu w nagłówku panelu administracyjnego i cofa nawigację Shell do poprzedniego ekranu.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku Wstecz wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void BackButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("..", false);
    }

    /// <summary>
    /// Otwiera moduł zarządzania różami różańcowymi (<c>AdminRosaries</c>).
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenRosaryManagementAsync()
    {
        await Shell.Current.GoToAsync("AdminRosaries");
    }

    /// <summary>
    /// Otwiera formularz tworzenia nowej róży różańcowej (<c>RosaryAdd</c>), przekazując rolę oraz identyfikator bieżącego użytkownika.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenRosaryAddAsync()
    {
        var navigationParameter = new Dictionary<string, object>
        {
            { "UserRole", UserRole },
            { "UserId", UserId }
        };
        await Shell.Current.GoToAsync("RosaryAdd", navigationParameter);
    }

    /// <summary>
    /// Otwiera moduł dodawania i edycji rozważań różańcowych (<c>MeditationAdd</c>).
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenMeditationAddAsync()
    {
        await Shell.Current.GoToAsync("MeditationAdd");
    }

    /// <summary>
    /// Otwiera panel przesyłania i podmiany plików audio MP3 dla tajemnic różańcowych (<c>MeditationAudioUpload</c>).
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenMeditationAudioUploadAsync()
    {
        await Shell.Current.GoToAsync("MeditationAudioUpload");
    }

    /// <summary>
    /// Otwiera formularz dodawania nowej parafii (<c>ParishAdd</c>).
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenParishAddAsync()
    {
        await Shell.Current.GoToAsync("ParishAdd");
    }

    /// <summary>
    /// Otwiera moduł edycji intencji parafialnych (<c>ParishIntentions</c>) dla administratora lub głównego zelatora.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenParishIntentionsAsync()
    {
        var navigationParameter = new Dictionary<string, object>
        {
            { "UserRole", UserRole },
            { "UserId", UserId },
            { "Mode", "Parish" }
        };
        await Shell.Current.GoToAsync("ParishIntentions", navigationParameter);
    }

    /// <summary>
    /// Otwiera moduł edycji intencji papieskich (<c>ParishIntentions</c> w trybie <c>Papal</c>) wyłącznie dla administratora.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenPapalIntentionsAsync()
    {
        var navigationParameter = new Dictionary<string, object>
        {
            { "UserRole", UserRole },
            { "UserId", UserId },
            { "Mode", "Papal" }
        };
        await Shell.Current.GoToAsync("ParishIntentions", navigationParameter);
    }

    /// <summary>
    /// Otwiera widok zmiany uprawnień użytkowników (<c>ChangeUserPrivilagies</c>) z przekazaną bieżącą rolą administratora lub zelatora.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenChangePrivilegesAsync()
    {
        var navigationParameter = new Dictionary<string, object>
        {
            { "UserRole", UserRole }
        };
        await Shell.Current.GoToAsync("ChangeUserPrivilagies", navigationParameter);
    }

    /// <summary>
    /// Otwiera moduł zarządzania zewnętrznymi numerami telefonów (<c>ExternalNumbers</c>).
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenExternalNumbersAsync()
    {
        await Shell.Current.GoToAsync("ExternalNumbers");
    }

    /// <summary>
    /// Otwiera rejestr zgód użytkowników (<c>AgreementsMenagement</c>).
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenAgreementsAsync()
    {
        await Shell.Current.GoToAsync("AgreementsMenagement");
    }

    /// <summary>
    /// Otwiera widok zarządzania zgłoszonymi błędami aplikacji (<c>ErrorManagement</c>).
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące nawigację Shell.</returns>
    private async Task OpenErrorReportsAsync()
    {
        await Shell.Current.GoToAsync("ErrorManagement");
    }
}
