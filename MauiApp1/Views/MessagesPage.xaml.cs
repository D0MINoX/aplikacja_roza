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
    /// Odczytuje identyfikator wybranej róży z klucza <c>RosaryId</c> i zapisuje go we właściwości strony.
    /// </summary>
    /// <param name="query">Słownik atrybutów nawigacyjnych przekazanych do strony.</param>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.ContainsKey("RosaryId"))
        {
            string _RosaryId = query["RosaryId"] as string;
            RosaryId = int.Parse(_RosaryId);
        }
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy pojawieniu się strony wiadomości na ekranie.
    /// Pobiera najnowszą listę komunikatów róży i ustawia widoczność przycisku tworzenia wiadomości (<c>FabButton</c>) na podstawie uprawnień użytkownika.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        UpdateData();
        FabButton.IsVisible = await _authService.CanUserSendSmsAsync();
    }

    /// <summary>
    /// Obsługuje kliknięcie pływającego przycisku dodawania nowej wiadomości (FAB).
    /// Wyświetla okno modalne <see cref="NewMessagePopup"/> i po jego zatwierdzeniu przekazuje utworzony komunikat do wysłania.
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

        var popup = new NewMessagePopup(new RosaryMessage());
        var result = await this.ShowPopupAsync<RosaryMessage>(popup);

        if (!result.WasDismissedByTappingOutsideOfPopup)
        {
            RosaryMessage message = result.Result;
            if (message != null)
            {
                SendMessage(message);
            }
        }

        _isLoading = false;
    }

    /// <summary>
    /// Uzupełnia metadane autora oraz daty utworzenia wiadomości na podstawie tokenu JWT i zapisuje ją na serwerze API.
    /// Jeżeli do róży przypisane są numery zewnętrzne, otwiera również domyślną aplikację SMS urządzenia z gotową treścią i listą odbiorców, a na końcu odświeża widok wiadomości.
    /// </summary>
    /// <param name="message">Obiekt nowej wiadomości zawierający tytuł i treść wprowadzone przez nadawcę.</param>
    private async void SendMessage(RosaryMessage message)
    {
        if (string.IsNullOrEmpty(_authService.Token))
        {
            return;
        }

        var handler = new JwtSecurityTokenHandler();
        var jsonToken = handler.ReadJwtToken(_authService.Token);

        var nameClaim = jsonToken.Claims.FirstOrDefault(c => c.Type == "unique_name" || c.Type == ClaimTypes.Name);
        string userName = nameClaim?.Value ?? "Brak Imienia";
        message.RosaryId = RosaryId;
        message.AuthorName = userName;
        message.CreatedAt = DateTime.Now;

        var success = await _messagesService.NewMessageAsync(message);

        if (success)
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
                    await DisplayAlertAsync("Błąd", "SMS nie jest obsługiwany na tym urządzeniu.", "OK");
                }
                catch (Exception ex)
                {
                    await DisplayAlertAsync("Błąd", $"Nie udało się wysłać SMS : {ex.Message}", "OK");
                }
            }

            UpdateData();
        }
    }

    /// <summary>
    /// Pobiera z serwera listę wiadomości przypisanych do bieżącej róży i aktualizuje kontrolkę <c>MessagesList</c>.
    /// Gdy lista zawiera elementy, automatycznie przewija widok na sam dół do najnowszej wiadomości.
    /// </summary>
    private async void UpdateData()
    {
        var message = await _messagesService.GetMessagesAsync(RosaryId);
        if (message.isSuccess)
        {
            MessagesList.ItemsSource = message.Data;
            if (message.Data?.Count > 0)
            {
                MessagesList.ScrollTo(
                    message.Data.Count - 1,
                    position: ScrollToPosition.End,
                    animate: false);
            }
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
}
