using MauiApp1.Models;
using Microsoft.Maui.Controls.Shapes;

namespace MauiApp1;

/// <summary>
/// Strona umożliwiająca zalogowanemu użytkownikowi wybór róży różańcowej działającej w obrębie wskazanej parafii.
/// Pozwala zaznaczyć jedną z dostępnych róż na liście i wysłać zgłoszenie o przyjęcie oczekujące na akceptację zelatora lub zmienić wybraną parafię.
/// </summary>
[QueryProperty(nameof(UserId), "UserId"), QueryProperty(nameof(Parish), "Parish")]
public partial class JoinRosaryPage : ContentPage
{
    private readonly RosaryService _rosaryService;
    public int UserId { get; set; }
    public int Parish { get; set; }
    private int _selectedRosaryId = -1;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="JoinRosaryPage"/> oraz ładuje elementy interfejsu z pliku XAML.
    /// Zapisuje referencję do serwisu róż różańcowych wykorzystywanego do pobierania dostępnych grup i wysyłania prośby o dołączenie.
    /// </summary>
    /// <param name="rosaryService">Serwis obsługujący komunikację z API w zakresie róż różańcowych.</param>
    public JoinRosaryPage(RosaryService rosaryService)
    {
        InitializeComponent();
        _rosaryService = rosaryService;
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy wyświetleniu strony wyboru róży na ekranie.
    /// Uruchamia pobranie i wyrenderowanie listy róż przypisanych do wybranej parafii (<see cref="Parish"/>).
    /// </summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        RosariesShow();
    }

    /// <summary>
    /// Pobiera z serwera listę róż różańcowych dostępnych w bieżącej parafii użytkownika.
    /// W głównym wątku UI grupowo aktualizuje kontener <c>RosariesContainer</c>, tworząc dla każdej róży interaktywny kafelek wyboru.
    /// </summary>
    private async void RosariesShow()
    {
        List<RosaryInfo> rosaryInfos = await _rosaryService.GetAvailableRosariesAsync(Parish);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            RosariesContainer.BatchBegin();
            try
            {
                RosariesContainer.Children.Clear(); // Czyścimy listę
                foreach (var rosary in rosaryInfos)
                {
                    try
                    {
                        var border = CreateRosaryCard(rosary);
                        RosariesContainer.Children.Add(border);
                    }
                    catch (Exception ex)
                    {
                        // Debugowanie, jeśli zasób "Primary" nadal robi problem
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

    /// <summary>
    /// Tworzy wizualny kafelek pojedynczej róży różańcowej w oparciu o styl zasobu <c>ListElement</c>.
    /// Dodaje obsługę gestu dotknięcia, która podświetla wybrany kafelek kolorem drugorzędnym, przywraca pozostałym kolor podstawowy i zapisuje identyfikator wybranej róży.
    /// </summary>
    /// <param name="rosary">Model informacji o róży różańcowej zawierający jej identyfikator oraz nazwę.</param>
    /// <returns>Skonfigurowana kontrolka <see cref="Border"/> gotowa do umieszczenia na liście wyboru róż.</returns>
    private Border CreateRosaryCard(RosaryInfo rosary)
    {
        var colorPrimary = (Color)Application.Current.Resources["Primary"];
        var colorMenu = (Color)Application.Current.Resources["Secondary"];
        var borderStyle = (Style)Application.Current.Resources["ListElement"];

        var border = new Border
        {
            Style = borderStyle
        };

        var tapGesture = new TapGestureRecognizer { CommandParameter = rosary.Id };
        tapGesture.Tapped += (s, e) =>
        {
            foreach (var child in RosariesContainer.Children)
            {
                if (child is Border b)
                {
                    b.BackgroundColor = colorPrimary;
                }
            }

            border.BackgroundColor = colorMenu;
            _selectedRosaryId = rosary.Id;
        };
        border.GestureRecognizers.Add(tapGesture);

        var label = new Label
        {
            Text = rosary.Name
        };
        border.Content = label;

        return border;
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku zatwierdzającego chęć dołączenia do zaznaczonej róży różańcowej.
    /// Sprawdza, czy użytkownik wybrał różę z listy, wysyła zgłoszenie przez <see cref="RosaryService"/> i po powodzeniu przekierowuje na stronę główną <c>//Home</c>.
    /// </summary>
    /// <param name="sender">Przycisk lub kafelek wywołujący wysłanie prośby o dołączenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void JoinButton_Tapped(object sender, TappedEventArgs e)
    {
        // I pasowało by jeszcze przy zapisaniu grupy zapisać parafię
        if (_selectedRosaryId == -1)
        {
            await DisplayAlertAsync("Błąd", "Najpierw wybierz różę z listy!", "OK");
            return;
        }

        var result = await _rosaryService.JoinRosaryAsync(UserId, _selectedRosaryId);

        if (result.IsSuccess)
        {
            await DisplayAlertAsync(
                "INFO",
                $"Wysłano prośbę do róży nr {_selectedRosaryId}. Poczekaj na zatwierdzenie przez Zelatora.",
                "OK");

            await Shell.Current.GoToAsync("//Home");
        }
        else
        {
            // Wyświetlamy konkretny błąd otrzymany z API
            await DisplayAlertAsync("BŁĄD API", result.ErrorMessage, "OK");
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku zmiany parafii na ekranie dołączania do róży.
    /// Przekazuje identyfikator bieżącego użytkownika i nawiguje do strony <c>SelectParish</c> w celu wyboru innej parafii.
    /// </summary>
    /// <param name="sender">Kontrolka wywołująca przejście do wyboru parafii.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void SelectParish_Tapped(object sender, TappedEventArgs e)
    {
        var navigationParameter = new Dictionary<string, object> { { "UserId", UserId } };
        await Shell.Current.GoToAsync("SelectParish", navigationParameter);
    }
}
