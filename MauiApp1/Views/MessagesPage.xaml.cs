using CommunityToolkit.Maui.Extensions;
using MauiApp1.Components;
using MauiApp1.Models;
using MauiApp1.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Strona tablicy ogłoszeń i wiadomości dla wybranej róży różańcowej.
/// Umożliwia wszystkim członkom odczyt komunikatów, natomiast uprawnionym użytkownikom pozwala publikować nowe wiadomości i jednocześnie rozsyłać je przez systemową aplikację SMS do członków zewnętrznych.
/// </summary>
public partial class MessagesPage : ContentPage, IQueryAttributable
{
    private int RosaryId { get; set; }
    public MessagesService _messagesService;
    public AuthService _authService;
    private bool _isLoading = false;
    private bool _canModerateMessages = false;
    private bool _hasAppeared = false;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="MessagesPage"/> oraz tworzy elementy wizualne z pliku XAML.
    /// Zapisuje wstrzyknięte serwisy wiadomości i uwierzytelniania używane do obsługi komunikatów róży.
    /// </summary>
    /// <param name="messagesService">Serwis komunikacji z API obsługujący pobieranie i publikowanie wiadomości oraz numerów SMS.</param>
    /// <param name="authService">Serwis uwierzytelniania udostępniający token użytkownika oraz weryfikację uprawnień do wysyłki SMS.</param>
    public MessagesPage(MessagesService messagesService, AuthService authService)
    {
        _messagesService = messagesService;
        _authService = authService;
        InitializeComponent();
    }

    /// <summary>
    /// Odbiera parametry zapytania przekazane podczas nawigacji Shell do widoku wiadomości.
    /// Bezpiecznie odczytuje identyfikator wybranej róży z klucza <c>RosaryId</c> i zapisuje go we właściwości strony.
    /// </summary>
    /// <param name="query">Słownik atrybutów nawigacyjnych przekazanych do strony.</param>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("RosaryId", out object? rawRosaryId) && rawRosaryId != null)
        {
            if (int.TryParse(rawRosaryId.ToString(), out int parsedId) && parsedId > 0)
            {
                bool changed = RosaryId != parsedId;
                RosaryId = parsedId;

                if (_hasAppeared && changed)
                {
                    _ = LoadMessagesWithSessionAsync();
                }
            }
        }
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy pojawieniu się strony wiadomości na ekranie.
    /// Upewnia się, że sesja JWT została przywrócona (np. po wejściu bezpośrednio z powiadomienia push),
    /// pobiera najnowszą listę komunikatów róży i ustawia widoczność przycisku tworzenia wiadomości (<c>FabButton</c>).
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _hasAppeared = true;
        await LoadMessagesWithSessionAsync();
    }

    private async Task LoadMessagesWithSessionAsync()
    {
        FabButton.IsVisible = false;

        if (string.IsNullOrEmpty(_authService.Token))
        {
            await _authService.CheckAndSetTokenAsync();
        }

        _canModerateMessages = await _authService.CanUserSendSmsAsync();
        FabButton.IsVisible = _canModerateMessages;
        await UpdateDataAsync();
    }

    /// <summary>
    /// Obsługuje kliknięcie pływającego przycisku dodawania nowej wiadomości (FAB).
    /// Wyświetla okno modalne <see cref="NewMessagePopup"/> i po jego zatwierdzeniu oczekuje na wysłanie utworzonego komunikatu.
    /// </summary>
    /// <param name="sender">Pływający przycisk akcji otwierający formularz nowej wiadomości.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnFabClicked(object sender, EventArgs e)
    {
        if (_isLoading)
        {
            return;
        }

        _isLoading = true;
        try
        {
            var popup = new NewMessagePopup(new RosaryMessage());
            var result = await this.ShowPopupAsync<RosaryMessage>(popup);

            if (!result.WasDismissedByTappingOutsideOfPopup)
            {
                RosaryMessage message = result.Result;
                if (message != null)
                {
                    await SendMessageAsync(message);
                }
            }
        }
        finally
        {
            _isLoading = false;
        }
    }

    /// <summary>
    /// Uzupełnia metadane autora oraz daty utworzenia wiadomości na podstawie tokenu JWT i zapisuje ją na serwerze API.
    /// W przypadku błędu wyświetla komunikat diagnostyczny, a po powodzeniu otwiera opcjonalnie systemowy kompozytor SMS dla członków zewnętrznych i odświeża listę wiadomości.
    /// </summary>
    /// <param name="message">Obiekt nowej wiadomości zawierający tytuł i treść wprowadzone przez nadawcę.</param>
    /// <returns>Zadanie asynchroniczne reprezentujące proces wysłania wiadomości i odświeżenia widoku.</returns>
    private async Task SendMessageAsync(RosaryMessage message)
    {
        if (string.IsNullOrEmpty(_authService.Token))
        {
            await DisplayAlertAsync("Brak sesji", "Zaloguj się ponownie, aby wysłać wiadomość.", "OK");
            return;
        }

        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);

        var nameClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "unique_name" || c.Type == ClaimTypes.Name);
        string userName = nameClaim?.Value ?? "Brak Imienia";
        message.RosaryId = RosaryId;
        message.AuthorName = userName;
        message.CreatedAt = DateTime.Now;

        var sendResult = await _messagesService.NewMessageWithErrorAsync(message);

        if (sendResult.IsSuccess)
        {
            var externalPhones = await _messagesService.getExternalNumbers(RosaryId);
            if (externalPhones != null && externalPhones.Any())
            {
                try
                {
                    string[] recipients = externalPhones.ToArray();
                    var smsMessage = new SmsMessage(
                        $"{message.MessageTitle}: {message.MessageBody}",
                        recipients);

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

            await UpdateDataAsync();
        }
        else
        {
            await DisplayAlertAsync("Błąd wysyłania", sendResult.ErrorMessage ?? "Nie udało się wysłać wiadomości.", "OK");
        }
    }

    /// <summary>
    /// Pobiera z serwera listę wiadomości przypisanych do bieżącej róży i aktualizuje kontrolkę <c>MessagesList</c>.
    /// Gdy lista zawiera elementy, automatycznie przewija widok na sam dół do najnowszej wiadomości; w przeciwnym razie aktywuje widok pustego stanu.
    /// </summary>
    /// <returns>Zadanie asynchroniczne reprezentujące odświeżenie listy ogłoszeń.</returns>
    private async Task UpdateDataAsync()
    {
        if (RosaryId <= 0)
        {
            MessagesList.ItemsSource = new List<RosaryMessage>();
            return;
        }

        var message = await _messagesService.GetMessagesAsync(RosaryId);
        if (message.isSuccess)
        {
            var items = message.Data ?? new List<RosaryMessage>();
            foreach (var item in items)
            {
                item.CanDelete = _canModerateMessages;
            }
            MessagesList.ItemsSource = items;
            if (items.Count > 0)
            {
                MessagesList.ScrollTo(
                    items.Count - 1,
                    position: ScrollToPosition.End,
                    animate: false);
            }
        }
        else
        {
            MessagesList.ItemsSource = new List<RosaryMessage>();
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku powrotu w nagłówku strony wiadomości.
    /// Cofa użytkownika do poprzedniego widoku na stosie nawigacji Shell bez animacji.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku Wstecz wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void BackButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("..", false);
    }

    /// <summary>
    /// Obsługuje usunięcie wybranego ogłoszenia przez uprawnionego lidera róży po wcześniejszym potwierdzeniu w oknie dialogowym.
    /// </summary>
    /// <param name="sender">Przycisk usunięcia zawierający w <c>CommandParameter</c> usuwany obiekt <see cref="RosaryMessage"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnDeleteMessageClicked(object sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: RosaryMessage msg } || msg.Id <= 0)
        {
            return;
        }

        bool confirmed = await DisplayAlertAsync(
            "Usuń ogłoszenie",
            $"Czy na pewno chcesz usunąć ogłoszenie „{msg.MessageTitle}”?",
            "Usuń",
            "Anuluj");

        if (!confirmed)
        {
            return;
        }

        var result = await _messagesService.DeleteMessageAsync(msg.Id);
        if (result.IsSuccess)
        {
            await UpdateDataAsync();
        }
        else
        {
            await DisplayAlertAsync("Błąd", result.ErrorMessage ?? "Nie udało się usunąć ogłoszenia.", "OK");
        }
    }

    /// <summary>
    /// Pozwala użytkownikowi zgłosić nieodpowiednią treść ogłoszenia administratorowi poprzez formularz <c>ReportBug</c>.
    /// </summary>
    /// <param name="sender">Przycisk zgłoszenia treści zawierający obiekt <see cref="RosaryMessage"/>.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void OnReportMessageClicked(object sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: RosaryMessage msg })
        {
            return;
        }

        bool confirmed = await DisplayAlertAsync(
            "Zgłoś ogłoszenie",
            $"Czy chcesz przejść do formularza zgłoszenia treści ogłoszenia „{msg.MessageTitle}” do administratora?",
            "Przejdź",
            "Anuluj");

        if (confirmed)
        {
            await Shell.Current.GoToAsync("ReportBug");
        }
    }
}
