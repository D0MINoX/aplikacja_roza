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
        PopupKeyboardHelper.Attach(this, FormScrollView);
    }

    private void OldPasswordEntry_Completed(object? sender, EventArgs e)
        => NewPasswordEntry.Focus();

    private void NewPasswordEntry_Completed(object? sender, EventArgs e)
        => NewPasswordRetypeEntry.Focus();

    private void NewPasswordRetypeEntry_Completed(object? sender, EventArgs e)
        => NewPasswordRetypeEntry.Unfocus();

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
        string oldPassword = OldPasswordEntry.Text ?? string.Empty;
        string newPassword = NewPasswordEntry.Text ?? string.Empty;
        string confirmPassword = NewPasswordRetypeEntry.Text ?? string.Empty;

        if (string.IsNullOrEmpty(oldPassword))
        {
            ErrorLabel.Text = "Podaj dotychczasowe hasło.";
            ErrorLabel.IsVisible = true;
            return;
        }

        if (newPassword.Length < 8 || newPassword.Length > 72)
        {
            ErrorLabel.Text = "Nowe hasło musi mieć od 8 do 72 znaków.";
            ErrorLabel.IsVisible = true;
            return;
        }

        if (newPassword != confirmPassword)
        {
            ErrorLabel.Text = "Hasła nie są takie same. Proszę spróbować ponownie.";
            ErrorLabel.IsVisible = true;
            return;
        }

        EditPasswordResult result = new EditPasswordResult
        {
            OldPassword = oldPassword,
            NewPassword = newPassword
        };

        await CloseAsync(result);
    }
}
