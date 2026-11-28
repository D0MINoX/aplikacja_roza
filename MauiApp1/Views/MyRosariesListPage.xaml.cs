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
    private int _userRole = 5;
    private bool _isSend = false;
    private bool _isLoading = false;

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

        if (idClaim != null && int.TryParse(idClaim.Value, out int userId))
        {
            List<RosaryInfo> rosaryInfos = new List<RosaryInfo>();

            if (_userRole == 0)
            {
                rosaryInfos = await _rosaryService.GetAllRosariesAsync();
            }
            else if (_userRole == 1)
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
                    _allRosaries.Clear();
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
    /// Zlicza liczbę udanych i odrzuconych wysyłek, a po zakończeniu prezentuje użytkownikowi podsumowanie lub powód błędu zwrócony przez API.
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

        foreach (var rosaryId in rosaryIds)
        {
            message.RosaryId = rosaryId;
            var sendResult = await _messagesService.NewMessageWithErrorAsync(message);
            if (sendResult.IsSuccess)
            {
                sentCount++;
            }
            else
            {
                lastError = sendResult.ErrorMessage;
            }
        }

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
        }
    }

    /// <summary>
    /// Czyści zbiór zaznaczonych identyfikatorów róż oraz przywraca wszystkim kafelkom w kontenerze <c>RosariesContainer</c> podstawowy kolor tła z zasobu <c>Primary</c>.
    /// Stosowana przy wyłączaniu trybu zaznaczania oraz po zakończeniu wysyłki wiadomości grupowej.
    /// </summary>
    private void ClearSelected()
    {
        _selectedRosaries.Clear();
        foreach (var child in RosariesContainer.Children)
        {
            if (child is Border border)
            {
                border.BackgroundColor = (Color)Application.Current.Resources["Primary"];
            }
        }
    }
}
