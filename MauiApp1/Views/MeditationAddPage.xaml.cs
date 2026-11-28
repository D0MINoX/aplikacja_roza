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
        HtmlEditorWebView.Navigated += async (s, e) =>
        {
            _isWebViewLoaded = true;
            bool isAppDarkTheme = Application.Current?.UserAppTheme == AppTheme.Dark
                || (Application.Current?.UserAppTheme == AppTheme.Unspecified && Application.Current?.RequestedTheme == AppTheme.Dark);
            await HtmlEditorWebView.EvaluateJavaScriptAsync($"setDarkMode({isAppDarkTheme.ToString().ToLower()})");
        };
        HtmlEditorWebView.Source = "editor.html";
    }

    /// <summary>
    /// Obsługuje kliknięcie przycisku zapisu zmian wprowadzonych w edytorze rozważań.
    /// Pobiera kod HTML za pomocą funkcji JavaScript <c>getHtml()</c>, waliduje wybór tajemnicy, dnia oraz niepustą treść, a po potwierdzeniu przez administratora wysyła rozważanie do bazy danych.
    /// </summary>
    /// <param name="sender">Przycisk zapisu zmian wywołujący zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Edit_Clicked(object sender, EventArgs e)
    {
        string htmlResult = await HtmlEditorWebView.EvaluateJavaScriptAsync("getHtml()");

        string description = System.Text.RegularExpressions.Regex.Unescape(htmlResult).Trim('"');

        // Walidacja (sprawdzamy description zamiast starego DescriptionEditor.Text)
        if (DayPicker.SelectedItem != null && MysteryPicker.SelectedItem != null && !string.IsNullOrEmpty(description) && description != "<p><br></p>")
        {
            int Date = int.Parse(DayPicker.SelectedItem.ToString());
            string Title = MysteryPicker.SelectedItem.ToString();
            string Link = null;

            var confirm = await DisplayAlertAsync("INFO", "Czy na pewno chcesz zmienić rozważanie?", "TAK", "NIE");
            if (confirm)
            {
                // Wysyłamy sformatowany kod HTML prosto do bazy danych!
                bool isSuccess = await _adminService.ModifyMeditationAsync(Title, description, Date, Link);
                if (isSuccess)
                {
                    await DisplayAlertAsync("INFO", "Zmieniono treść rozważania", "OK");
                }
                else
                {
                    await DisplayAlertAsync("Błąd", "Błąd dodawania rozważania", "OK");
                }
            }
        }
    }

    /// <summary>
    /// Obsługuje zmianę wybranej pozycji w kontrolce wyboru tajemnicy (<c>MysteryPicker</c>) lub dnia (<c>DayPicker</c>).
    /// Pobiera z serwera istniejące rozważanie dla wskazanej pary parametrów i wstrzykuje jego treść HTML do edytora JavaScript funkcją <c>setHtml()</c>.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="Picker"/>, w której zmieniono wybraną wartość.</param>
    /// <param name="e">Argumenty zdarzenia zmiany wybranego elementu.</param>
    private async void OnDetailChanged(object sender, EventArgs e)
    {
        if (!_isWebViewLoaded)
        {
            return;
        }

        if (MysteryPicker.SelectedItem != null && DayPicker.SelectedItem != null)
        {
            int Date = int.Parse(DayPicker.SelectedItem.ToString()!);
            string Title = MysteryPicker.SelectedItem.ToString()!;

            var data = await _meditationsService.GetMeditationData(Date, Title);
            if (data != null)
            {
                string safeHtml = System.Web.HttpUtility.JavaScriptStringEncode(data.Content);
                await HtmlEditorWebView.EvaluateJavaScriptAsync($"setHtml(\"{safeHtml}\")");
            }
            else
            {
                await HtmlEditorWebView.EvaluateJavaScriptAsync("setHtml('')");
            }
        }
    }
}
