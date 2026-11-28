using CommunityToolkit.Maui.Views;
using MauiApp1.Models;

namespace MauiApp1.Components;

/// <summary>
/// Modalne okno dialogowe umożliwiające zalogowanemu użytkownikowi bezpieczną zmianę hasła do konta.
/// Przeprowadza wstępną walidację zgodności nowego hasła z jego powtórzeniem i zwraca obiekt <see cref="EditPasswordResult"/> do widoku profilu.
/// </summary>
public partial class EditPasswordPopup : Popup<EditPasswordResult>
{
    /// <summary>
    /// Inicjalizuje okno dialogowe zmiany hasła oraz tworzy kontrolki formularza zdefiniowane w pliku XAML.
    /// Przygotowuje pola wprowadzania starego i nowego hasła do interakcji z użytkownikiem.
    /// </summary>
    public EditPasswordPopup()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku anulowania i zamyka okno dialogowe bez wprowadzania zmian.
    /// Zwraca wartość <c>null</c> do strony wywołującej, informując o rezygnacji ze zmiany hasła.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku zamykającego, która wywołała zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia powiązane z akcją zamknięcia okna.</param>
    private async void CloseTapped(object sender, EventArgs e)
        => await CloseAsync(null);

    /// <summary>
    /// Weryfikuje, czy nowe hasło oraz jego potwierdzenie są identyczne, a w razie niezgodności wyświetla komunikat błędu w oknie.
    /// Gdy walidacja przebiegnie pomyślnie, zamyka popup i przekazuje uzupełniony obiekt <see cref="EditPasswordResult"/> do dalszej wysyłki do API.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku zapisu, która wywołała zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia lub dotknięcia przycisku zapisu.</param>
    private async void SaveTapped(object sender, EventArgs e)
    {
        if (NewPasswordEntry.Text == NewPasswordRetypeEntry.Text)
        {
            EditPasswordResult result = new EditPasswordResult
            {
                OldPassword = OldPasswordEntry.Text,
                NewPassword = NewPasswordEntry.Text
            };

            await CloseAsync(result);
        }
        else
        {
            ErrorLabel.Text = "Hasła nie są takie same. Proszę spróbować ponownie.";
            ErrorLabel.IsVisible = true;
        }
    }
}
