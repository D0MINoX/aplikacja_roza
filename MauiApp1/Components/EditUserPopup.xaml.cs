using CommunityToolkit.Maui.Views;
using MauiApp1.Models;

namespace MauiApp1.Components;

/// <summary>
/// Modalne okno dialogowe służące do edycji podstawowych danych osobowych zalogowanego użytkownika.
/// Pozwala na modyfikację imienia, nazwiska, adresu e-mail/telefonu oraz przypisanej parafii i zwraca zaktualizowane dane w obiekcie <see cref="EditUserResult"/>.
/// </summary>
public partial class EditUserPopup : Popup<EditUserResult>
{
    private readonly List<(int? Id, string Label)> _parishOptions = new();

    /// <summary>
    /// Inicjalizuje okno edycji profilu użytkownika i wstępnie uzupełnia pola formularza jego dotychczasowymi danymi oraz listą parafii.
    /// Ułatwia użytkownikowi korektę wybranych informacji lub zmianę przypisanej parafii bez konieczności ponownego wpisywania wszystkich pól.
    /// </summary>
    /// <param name="name">Aktualne imię użytkownika wyświetlane w polu edycji imienia.</param>
    /// <param name="surname">Aktualne nazwisko użytkownika wyświetlane w polu edycji nazwiska.</param>
    /// <param name="email">Aktualny adres e-mail lub login użytkownika wyświetlany w formularzu.</param>
    /// <param name="parishes">Opcjonalna lista dostępnych parafii do wyboru w kontrolce <c>ParishPicker</c>.</param>
    /// <param name="currentParishId">Identyfikator aktualnie przypisanej parafii użytkownika lub <c>null</c>, gdy nie należy do żadnej parafii.</param>
    public EditUserPopup(string name, string surname, string email, List<Parish>? parishes = null, int? currentParishId = null)
    {
        InitializeComponent();
        NameEntry.Text = name;
        SurnameEntry.Text = surname;
        EmailEntry.Text = email;

        _parishOptions.Add((null, "Brak parafii"));
        if (parishes != null)
        {
            foreach (var parish in parishes)
            {
                _parishOptions.Add((parish.Id, parish.Name));
            }
        }

        ParishPicker.ItemsSource = _parishOptions.Select(o => o.Label).ToList();

        int selectedIndex = 0;
        if (currentParishId.HasValue && currentParishId.Value > 0)
        {
            int foundIndex = _parishOptions.FindIndex(o => o.Id == currentParishId.Value);
            if (foundIndex >= 0)
            {
                selectedIndex = foundIndex;
            }
        }

        ParishPicker.SelectedIndex = selectedIndex;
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
    /// Odczytuje wprowadzone przez użytkownika wartości z pól tekstowych oraz wybraną parafię, usuwając nadmiarowe białe znaki na początku i końcu tekstu.
    /// Zamyka okno dialogowe i zwraca obiekt <see cref="EditUserResult"/> gotowy do przesłania do serwisu autoryzacji.
    /// </summary>
    /// <param name="sender">Obiekt przycisku zapisu, który wywołał zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia zatwierdzenia formularza edycji.</param>
    private async void SaveTapped(object sender, EventArgs e)
    {
        int? selectedParishId = (ParishPicker.SelectedIndex >= 0 && ParishPicker.SelectedIndex < _parishOptions.Count)
            ? _parishOptions[ParishPicker.SelectedIndex].Id
            : null;

        EditUserResult result = new EditUserResult
        {
            Name = NameEntry.Text?.Trim() ?? "",
            Surname = SurnameEntry.Text?.Trim() ?? "",
            Email = EmailEntry.Text?.Trim() ?? "",
            ParishId = selectedParishId
        };
        await CloseAsync(result);
    }
}
