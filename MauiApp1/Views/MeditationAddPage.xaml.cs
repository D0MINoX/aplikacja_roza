using MauiApp1.Services;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego umożliwiająca tworzenie i edycję sformatowanych w HTML rozważań różańcowych.
/// Osadza w kontrolce <see cref="WebView"/> lokalny edytor tekstowy Quill (<c>editor.html</c>) i pozwala wczytywać oraz zapisywać treść rozważań dla wybranej tajemnicy i dnia (0–31).
/// </summary>
public partial class MeditationAddPage : ContentPage
{
    private readonly AdminService _adminService;
    private bool _isWebViewLoaded = false;
    private readonly MeditationsService _meditationsService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="MeditationAddPage"/> oraz przygotowuje listę wyboru dni i edytor HTML.
    /// Po załadowaniu pliku <c>editor.html</c> w kontrolce <c>HtmlEditorWebView</c> automatycznie synchronizuje tryb ciemny edytora z motywem aplikacji.
    /// </summary>
    /// <param name="adminService">Serwis administracyjny służący do zapisywania zmodyfikowanych rozważań na serwerze.</param>
    /// <param name="meditationsService">Serwis rozważań umożliwiający pobranie aktualnej treści edytowanego dnia i tajemnicy.</param>
    public MeditationAddPage(AdminService adminService, MeditationsService meditationsService)
    {
        _adminService = adminService;
        _meditationsService = meditationsService;
        InitializeComponent();
        List<int> days = Enumerable.Range(0, 32).ToList();
        DayPicker.ItemsSource = days;
        HtmlEditorWebView.Navigating += (s, e) =>
        {
            if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                uri.Host != "0.0.0.1" &&
                uri.Host != "0.0.0.0" &&
                uri.Host != "localhost" &&
                !e.Url.EndsWith("editor.html", StringComparison.OrdinalIgnoreCase))
            {
                e.Cancel = true;
            }
        };
        HtmlEditorWebView.Navigated += async (s, e) =>
        {
            _isWebViewLoaded = true;
            bool isAppDarkTheme = Application.Current?.UserAppTheme == AppTheme.Dark
                || (Application.Current?.UserAppTheme == AppTheme.Unspecified && Application.Current?.RequestedTheme == AppTheme.Dark);
            await HtmlEditorWebView.EvaluateJavaScriptAsync($"setDarkMode({isAppDarkTheme.ToString().ToLower()})");

            if (MysteryPicker.SelectedItem != null && DayPicker.SelectedItem != null)
            {
                await LoadSelectedMeditationAsync();
            }
        };
        HtmlEditorWebView.Source = "editor.html";
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku zapisu zmian wprowadzonych w edytorze rozważań.
    /// Pobiera kod HTML za pomocą funkcji JavaScript <c>getHtml()</c>, waliduje wybór tajemnicy, dnia oraz niepustą treść, a po potwierdzeniu wysyła rozważanie do bazy danych.
    /// </summary>
    /// <param name="sender">Przycisk zapisu zmian wywołujący zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Edit_Clicked(object sender, EventArgs e)
    {
        if (MysteryPicker.SelectedItem == null || DayPicker.SelectedItem == null)
        {
            await DisplayAlertAsync("Brak wyboru", "Wybierz najpierw tajemnicę oraz dzień rozważania.", "OK");
            return;
        }

        string htmlResult = await HtmlEditorWebView.EvaluateJavaScriptAsync("getHtml()");
        string description = string.IsNullOrEmpty(htmlResult)
            ? string.Empty
            : System.Text.RegularExpressions.Regex.Unescape(htmlResult).Trim('"');

        if (string.IsNullOrWhiteSpace(description) || description == "<p><br></p>")
        {
            await DisplayAlertAsync("Pusta treść", "Wprowadź treść rozważania przed zapisaniem.", "OK");
            return;
        }

        int date = int.Parse(DayPicker.SelectedItem.ToString()!);
        string title = MysteryPicker.SelectedItem.ToString()!;

        var confirm = await DisplayAlertAsync("Potwierdzenie", "Czy na pewno chcesz zapisać zmiany w tym rozważaniu?", "Tak", "Anuluj");
        if (confirm)
        {
            bool isSuccess = await _adminService.ModifyMeditationAsync(title, description, date, null);
            if (isSuccess)
            {
                await DisplayAlertAsync("Zapisano", "Zmieniono treść rozważania.", "OK");
            }
            else
            {
                await DisplayAlertAsync("Błąd", "Nie udało się zapisać rozważania. Sprawdź uprawnienia lub połączenie.", "OK");
            }
        }
    }

    /// <summary>
    /// Obsługuje zmianę wybranej pozycji w kontrolce wyboru tajemnicy (<c>MysteryPicker</c>) lub dnia (<c>DayPicker</c>).
    /// Pobiera z serwera istniejące rozważanie dla wskazanej pary parametrów i wstrzykuje jego treść HTML do edytora funkcją <c>setHtml()</c>.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="Picker"/>, w której zmieniono wybraną wartość.</param>
    /// <param name="e">Argumenty zdarzenia zmiany wybranego elementu.</param>
    private async void OnDetailChanged(object sender, EventArgs e)
    {
        if (!_isWebViewLoaded)
        {
            return;
        }

        await LoadSelectedMeditationAsync();
    }

    private async Task LoadSelectedMeditationAsync()
    {
        if (MysteryPicker.SelectedItem != null && DayPicker.SelectedItem != null)
        {
            int date = int.Parse(DayPicker.SelectedItem.ToString()!);
            string title = MysteryPicker.SelectedItem.ToString()!;

            var data = await _meditationsService.GetMeditationData(date, title);
            if (data != null)
            {
                string safeHtml = System.Web.HttpUtility.JavaScriptStringEncode(data.Content ?? string.Empty);
                await HtmlEditorWebView.EvaluateJavaScriptAsync($"setHtml(\"{safeHtml}\")");
            }
            else
            {
                await HtmlEditorWebView.EvaluateJavaScriptAsync("setHtml('')");
            }
        }
    }
}
