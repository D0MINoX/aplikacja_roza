using CommunityToolkit.Maui.Views;
using MauiApp1.Models;

namespace MauiApp1.Components;

/// <summary>
/// Modalne okno dialogowe służące do edycji podstawowych danych osobowych zalogowanego użytkownika.
/// Pozwala na modyfikację imienia, nazwiska oraz adresu e-mail/telefonu i zwraca zaktualizowane dane w obiekcie <see cref="EditUserResult"/>.
/// </summary>
public partial class EditUserPopup : Popup<EditUserResult>
{
    /// <summary>
    /// Inicjalizuje okno edycji profilu użytkownika i wstępnie uzupełnia pola formularza jego dotychczasowymi danymi.
    /// Ułatwia użytkownikowi korektę wybranych informacji bez konieczności ponownego wpisywania wszystkich pól.
    /// </summary>
    /// <param name="name">Aktualne imię użytkownika wyświetlane w polu edycji imienia.</param>
    /// <param name="surname">Aktualne nazwisko użytkownika wyświetlane w polu edycji nazwiska.</param>
    /// <param name="email">Aktualny adres e-mail lub login użytkownika wyświetlany w formularzu.</param>
    public EditUserPopup(string name, string surname, string email)
    {
        InitializeComponent();
        NameEntry.Text = name;
        SurnameEntry.Text = surname;
        EmailEntry.Text = email;
    }

    /// <summary>
    /// Obsługuje akcję anulowania edycji profilu i zamyka okno dialogowe bez zapisywania zmian.
    /// Zwraca wartość <c>null</c>, dzięki czemu strona profilu pomija wywołanie aktualizacji w API.
    /// </summary>
    /// <param name="sender">Obiekt przycisku anulowania będący źródłem zdarzenia.</param>
    /// <param name="e">Argumenty zdarzenia zamknięcia okna dialogowego.</param>
    private async void CloseTapped(object sender, EventArgs e)
        => await CloseAsync(null);

    /// <summary>
    /// Odczytuje wprowadzone przez użytkownika wartości z pól tekstowych, usuwając nadmiarowe białe znaki na początku i końcu tekstu.
    /// Zamyka okno dialogowe i zwraca obiekt <see cref="EditUserResult"/> gotowy do przesłania do serwisu autoryzacji.
    /// </summary>
    /// <param name="sender">Obiekt przycisku zapisu, który wywołał zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia zatwierdzenia formularza edycji.</param>
    private async void SaveTapped(object sender, EventArgs e)
    {
        EditUserResult result = new EditUserResult
        {
            Name = NameEntry.Text?.Trim() ?? "",
            Surname = SurnameEntry.Text?.Trim() ?? "",
            Email = EmailEntry.Text?.Trim() ?? ""
        };
        await CloseAsync(result);
    }
}
