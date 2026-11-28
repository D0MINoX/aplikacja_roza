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
    private bool _isSend = false;
    private bool _isLoading = false;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="MyRosariesListPage"/> oraz kolekcje identyfikatorów róż.
    /// Przypisuje wstrzyknięte serwisy aplikacyjne i od razu uruchamia pobieranie oraz renderowanie listy róż różańcowych.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania dostarczający token JWT zalogowanego użytkownika.</param>
    /// <param name="rosaryService">Serwis służący do pobierania listy róż w parafii lub wszystkich róż w systemie.</param>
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
        RosariesShow();
    }

    /// <summary>
    /// Pobiera róże różańcowe przypisane do parafii zalogowanego użytkownika, a w razie ich braku wczytuje wszystkie róże dostępne w bazie.
    /// W głównym wątku UI tworzy kafelki poszczególnych róż wewnątrz <c>RosariesContainer</c> i rejestruje ich identyfikatory w zbiorze <c>_allRosaries</c>.
    /// </summary>
    private async void RosariesShow()
    {
        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);
        var IdClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);

        if (IdClaim != null && int.TryParse(IdClaim.Value, out int Id))
        {
            List<RosaryInfo> rosaryInfos = new List<RosaryInfo>();
            var response = await _parishService.GetUserParish(Id);
            if (response.isSuccess)
            {
                if (response.Data.Id != null)
                {
                    rosaryInfos = await _rosaryService.GetAvailableRosariesAsync(response.Data.Id);
                }
            }

            if (rosaryInfos.Count < 1)
            {
                rosaryInfos = await _rosaryService.GetAllRosariesAsync();
            }

            MainThread.BeginInvokeOnMainThread(() =>
            {
                RosariesContainer.BatchBegin();
                try
                {
                    RosariesContainer.Children.Clear();
                    foreach (var rosary in rosaryInfos)
                    {
                        try
                        {
                            var border = CreateRosaryCard(rosary.Name, rosary.Id);
                            RosariesContainer.Children.Add(border);
                            _allRosaries.Add(rosary.Id);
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
    /// Tworzy interaktywny kafelek reprezentujący pojedynczą różę różańcową na liście.
    /// W trybie wysyłania wiadomości dotknięcie kafelka przełącza jego zaznaczenie i kolor tła, natomiast w trybie zwykłym otwiera widok <c>MyRosaryGroup</c> dla danej róży.
    /// </summary>
    /// <param name="rosary">Nazwa róży różańcowej wyświetlana na kafelku.</param>
    /// <param name="rosaryId">Unikalny identyfikator róży używany do zaznaczania lub nawigacji.</param>
    /// <returns>Gotowy obiekt <see cref="Border"/> z przypisaną nazwą róży oraz gestem dotknięcia.</returns>
    private Border CreateRosaryCard(string rosary, int rosaryId)
    {
        var colorPrimary = (Color)Application.Current.Resources["Primary"];
        var colorSecondary = (Color)Application.Current.Resources["Secondary"];
        var colorOutline = (Color)Application.Current.Resources["Accent"];

        var border = new Border
        {
            Style = (Style)Application.Current.Resources["ListElement"],
        };
        var tapGesture = new TapGestureRecognizer();
        tapGesture.Tapped += async (s, e) =>
        {
            if (_isSend)
            {
                Border tappedBorder = s as Border;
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
            else
            {
                var navigationParameter = new Dictionary<string, object> { { "RosaryId", rosaryId.ToString() } };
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
    /// Wywołuje okno tworzenia wiadomości dla zbioru <c>_selectedRosaries</c> i resetuje kolory zaznaczonych kafelków.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku wysyłania do wybranych róż.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void ConfirmSend_Tapped(object sender, EventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        _isLoading = true;

        SendMessages(_selectedRosaries);
        ClearSelected();

        _isLoading = false;
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku wysyłki wiadomości jednocześnie do wszystkich widocznych na liście róż różańcowych.
    /// Przekazuje pełny zbiór identyfikatorów <c>_allRosaries</c> do procedury tworzenia i rozsyłania komunikatu oraz czyści wizualne zaznaczenia.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku wysyłania wiadomości do wszystkich róż.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void SendToAll_Tapped(object sender, EventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        _isLoading = true;

        SendMessages(_allRosaries);
        ClearSelected();

        _isLoading = false;
    }

    /// <summary>
    /// Otwiera okno modalne <see cref="NewMessagePopup"/> i po zatwierdzeniu treści rozsyła wiadomość kolejno do każdej róży ze wskazanego zbioru.
    /// Odczytuje imię i nazwisko nadawcy z tokenu JWT, publikuje wiadomości przez <see cref="MessagesService"/> i wyświetla potwierdzenie zakończenia wysyłki.
    /// </summary>
    /// <param name="rosaryIds">Zbiór identyfikatorów róż różańcowych będących adresatami nowej wiadomości.</param>
    private async void SendMessages(HashSet<int> rosaryIds)
    {
        var popup = new NewMessagePopup(new RosaryMessage());
        var result = await this.ShowPopupAsync<RosaryMessage>(popup);

        if (!result.WasDismissedByTappingOutsideOfPopup)
        {
            RosaryMessage message = result.Result;
            if (message != null && rosaryIds.Count > 0)
            {
                if (string.IsNullOrEmpty(_authService.Token))
                {
                    return;
                }

                var handler = new JwtSecurityTokenHandler();
                var jsonToken = handler.ReadJwtToken(_authService.Token);

                var nameClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "unique_name" || c.Type == ClaimTypes.Name);
                string userName = nameClaim?.Value ?? "Brak Imienia";
                message.AuthorName = userName;
                message.CreatedAt = DateTime.Now;

                foreach (var rosaryId in rosaryIds)
                {
                    message.RosaryId = rosaryId;
                    await _messagesService.NewMessageAsync(message);
                }

                await DisplayAlertAsync("info", "wiadomości zostały wysłane", "OK");
            }
        }
    }

    /// <summary>
    /// Przywraca wszystkim kafelkom róż w kontenerze <c>RosariesContainer</c> podstawowy kolor tła z zasobu <c>Primary</c>.
    /// Stosowana przy wyłączaniu trybu zaznaczania oraz po zleceniu wysyłki wiadomości grupowej.
    /// </summary>
    private void ClearSelected()
    {
        foreach (var child in RosariesContainer.Children)
        {
            if (child is Border border)
            {
                border.BackgroundColor = (Color)Application.Current.Resources["Primary"];
            }
        }
    }
}
