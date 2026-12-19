using CommunityToolkit.Maui.Views;
using MauiApp1.Models;

namespace MauiApp1.Components;

/// <summary>
/// Modalne okno dialogowe przeznaczone dla zelatorów i administratorów do redagowania nowej wiadomości dla członków róży różańcowej.
/// Uzupełnia przekazany model <see cref="RosaryMessage"/> o tytuł i treść ogłoszenia, które następnie może zostać zapisane w API lub rozesłane przez SMS.
/// </summary>
public partial class NewMessagePopup : Popup<RosaryMessage>
{
    private RosaryMessage _message;

    /// <summary>
    /// Inicjalizuje okno tworzenia wiadomości oraz zapamiętuje bazowy obiekt <see cref="RosaryMessage"/> zawierający metadane róży i nadawcy.
    /// Po zatwierdzeniu formularza obiekt ten zostanie uzupełniony o wpisany tytuł i treść komunikatu.
    /// </summary>
    /// <param name="message">Wstępnie utworzony model wiadomości z przypisanym identyfikatorem róży różańcowej i autora.</param>
    public NewMessagePopup(RosaryMessage message)
    {
        InitializeComponent();
        _message = message;
        PopupKeyboardHelper.Attach(this, FormScrollView);
    }

    private void TitleEntry_Completed(object? sender, EventArgs e)
    {
        BodyEditor.Focus();
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku anulowania i zamyka okno bez wysyłania wiadomości.
    /// Zwraca wartość <c>null</c> do widoku wywołującego, przerywając proces publikacji komunikatu.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku anulowania, która wywołała zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia anulowania redagowania wiadomości.</param>
    public async void Cancel_Tapped(object sender, EventArgs e)
    {
        await this.CloseAsync(null);
    }

    /// <summary>
    /// Weryfikuje, czy nadawca uzupełnił tytuł oraz treść ogłoszenia, przypisuje je do obiektu wiadomości i zamyka okno dialogowe.
    /// W przypadku pustych pól wyświetla komunikat walidacyjny bez zamykania formularza; po zatwierdzeniu zwraca uzupełniony model <see cref="RosaryMessage"/>.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku wysyłania będąca źródłem zdarzenia.</param>
    /// <param name="e">Argumenty zdarzenia zatwierdzenia nowej wiadomości.</param>
    public async void Send_Tapped(object sender, EventArgs e)
    {
        string title = TitleEntry.Text?.Trim() ?? string.Empty;
        string body = BodyEditor.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(body))
        {
            ValidationLabel.Text = "Wpisz zarówno tytuł, jak i treść wiadomości.";
            ValidationLabel.IsVisible = true;
            return;
        }

        ValidationLabel.IsVisible = false;
        _message.MessageTitle = title;
        _message.MessageBody = body;
        await this.CloseAsync(_message);
    }
}
