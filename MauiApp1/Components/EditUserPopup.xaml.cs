using CommunityToolkit.Maui.Views;
using MauiApp1.Models;

namespace MauiApp1.Components;

/// <summary>
/// Modalne okno dialogowe służące do edycji podstawowych danych osobowych zalogowanego użytkownika.
/// Pozwala na modyfikację imienia, nazwiska, adresu e-mail/telefonu oraz przypisanej parafii (z wyszukiwaniem filtrującym listę na bieżąco) i zwraca zaktualizowane dane w obiekcie <see cref="EditUserResult"/>.
/// </summary>
public partial class EditUserPopup : Popup<EditUserResult>
{
    private readonly List<(int? Id, string Label, string? City)> _parishOptions = new();
    private int? _selectedParishId;
    private bool _updatingCityFilter;

    /// <summary>
    /// Inicjalizuje okno edycji profilu użytkownika i wstępnie uzupełnia pola formularza jego dotychczasowymi danymi oraz listą parafii.
    /// Ułatwia użytkownikowi korektę wybranych informacji lub zmianę przypisanej parafii bez konieczności ponownego wpisywania wszystkich pól.
    /// </summary>
    /// <param name="name">Aktualne imię użytkownika wyświetlane w polu edycji imienia.</param>
    /// <param name="surname">Aktualne nazwisko użytkownika wyświetlane w polu edycji nazwiska.</param>
    /// <param name="email">Aktualny adres e-mail lub login użytkownika wyświetlany w formularzu.</param>
    /// <param name="parishes">Opcjonalna lista dostępnych parafii do wyboru na przeszukiwalnej liście.</param>
    /// <param name="currentParishId">Identyfikator aktualnie przypisanej parafii użytkownika lub <c>null</c>, gdy nie należy do żadnej parafii.</param>
    public EditUserPopup(string name, string surname, string email, List<Parish>? parishes = null, int? currentParishId = null)
    {
        InitializeComponent();
        NameEntry.Text = name;
        SurnameEntry.Text = surname;
        EmailEntry.Text = email;

        _parishOptions.Add((-1, "Brak parafii", null));
        if (parishes != null)
        {
            foreach (var parish in parishes)
            {
                _parishOptions.Add((parish.Id, parish.Name, parish.City));
            }
        }

        if (currentParishId.HasValue && currentParishId.Value > 0 && _parishOptions.Any(o => o.Id == currentParishId.Value))
        {
            _selectedParishId = currentParishId.Value;
        }

        _updatingCityFilter = true;
        try
        {
            CityPicker.ItemsSource = ParishPickerPopup.BuildCityOptions(parishes ?? Enumerable.Empty<Parish>());
            CityPicker.SelectedIndex = 0;
        }
        finally
        {
            _updatingCityFilter = false;
        }

        UpdateSelectedLabel();
        RefreshParishList();
        PopupKeyboardHelper.Attach(this, FormScrollView);
    }

    /// <summary>
    /// Aktualizuje etykietę z nazwą aktualnie wybranej parafii.
    /// </summary>
    private void UpdateSelectedLabel()
    {
        var match = _parishOptions.FirstOrDefault(o => o.Id == _selectedParishId);
        string label = string.IsNullOrEmpty(match.Label) ? "Brak parafii" : match.Label;
        SelectedParishLabel.Text = $"Wybrana: {label}";
    }

    /// <summary>
    /// Odświeża listę parafii pasujących do wybranej miejscowości oraz frazy z pola wyszukiwania i podświetla aktualnie wybraną pozycję.
    /// </summary>
    private void RefreshParishList()
    {
        string query = ParishSearchEntry.Text ?? string.Empty;
        string? selectedCity = CityPicker.SelectedItem as string;
        bool hasCityFilter = !string.IsNullOrWhiteSpace(selectedCity) && selectedCity != ParishPickerPopup.AllCitiesOption;
        var colorSelected = (Color)Application.Current.Resources["TertiaryFaded"];
        var borderStyle = (Style)Application.Current.Resources["ListElement"];

        ParishList.BatchBegin();
        try
        {
            ParishList.Children.Clear();
            int count = 0;

            foreach (var option in _parishOptions)
            {
                // opcja "Brak parafii" (-1) jest zawsze widoczna na górze listy
                bool isNone = option.Id == -1 || option.Id == null;
                if (!isNone)
                {
                    if (!ParishPickerPopup.MatchesCity(option.City, selectedCity))
                    {
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(query)
                        && !ParishPickerPopup.Matches(option.Label, query)
                        && !ParishPickerPopup.Matches(option.City ?? string.Empty, query))
                    {
                        continue;
                    }
                }

                var border = new Border { Style = borderStyle };
                if (option.Id == _selectedParishId)
                {
                    border.BackgroundColor = colorSelected;
                }

                var tap = new TapGestureRecognizer();
                var captured = option;
                tap.Tapped += (s, e) =>
                {
                    ParishSearchEntry.Unfocus();
                    _selectedParishId = captured.Id;
                    UpdateSelectedLabel();
                    RefreshParishList();
                };
                border.GestureRecognizers.Add(tap);

                var nameLabel = new Label { Text = option.Label };
                if (!isNone && !string.IsNullOrWhiteSpace(option.City))
                {
                    var cityLabel = new Label
                    {
                        Text = option.City.Trim(),
                        FontSize = 12
                    };
                    cityLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");
                    border.Content = new VerticalStackLayout
                    {
                        Spacing = 2,
                        Children = { nameLabel, cityLabel }
                    };
                }
                else
                {
                    border.Content = nameLabel;
                }

                ParishList.Children.Add(border);
                if (!isNone)
                {
                    count++;
                }
            }

            if (count == 0 && (!string.IsNullOrWhiteSpace(query) || hasCityFilter))
            {
                var empty = new Label
                {
                    Text = "Nie znaleziono parafii.",
                    HorizontalTextAlignment = TextAlignment.Center,
                    Margin = new Thickness(0, 10)
                };
                empty.SetDynamicResource(Label.TextColorProperty, "FadedText");
                ParishList.Children.Add(empty);
            }
        }
        finally
        {
            ParishList.BatchCommit();
        }
    }

    private void CityPicker_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_updatingCityFilter)
        {
            return;
        }

        RefreshParishList();
    }

    /// <summary>
    /// Odświeża listę parafii po każdej zmianie tekstu w polu wyszukiwania.
    /// </summary>
    /// <param name="sender">Pole wyszukiwania parafii.</param>
    /// <param name="e">Argumenty zdarzenia zmiany tekstu.</param>
    private void ParishSearchEntry_TextChanged(object? sender, TextChangedEventArgs e)
    {
        RefreshParishList();
    }

    private void NameEntry_Completed(object? sender, EventArgs e)
        => SurnameEntry.Focus();

    private void SurnameEntry_Completed(object? sender, EventArgs e)
        => EmailEntry.Focus();

    private void EmailEntry_Completed(object? sender, EventArgs e)
        => EmailEntry.Unfocus();

    private async void ParishSearchEntry_Focused(object? sender, FocusEventArgs e)
    {
        await Task.Delay(120);
        if (FormScrollView != null && ParishSearchEntry != null)
        {
            await FormScrollView.ScrollToAsync(ParishSearchEntry, ScrollToPosition.Start, true);
        }
    }

    private void ParishSearchEntry_Completed(object? sender, EventArgs e)
        => ParishSearchEntry.Unfocus();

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
        EditUserResult result = new EditUserResult
        {
            Name = NameEntry.Text?.Trim() ?? "",
            Surname = SurnameEntry.Text?.Trim() ?? "",
            Email = EmailEntry.Text?.Trim() ?? "",
            ParishId = _selectedParishId
        };
        await CloseAsync(result);
    }
}
