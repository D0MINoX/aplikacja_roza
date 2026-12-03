using MauiApp1.Services;

namespace MauiApp1;

/// <summary>
/// Strona ustawień aplikacji skupiająca opcje konta użytkownika, przełącznik motywu jasnego i ciemnego, ustawienia pamięci offline (tekst i audio MP3) oraz harmonogram przypomnień.
/// Zapewnia także szybki dostęp do formularza zgłaszania błędów oraz wbudowanej instrukcji obsługi aplikacji.
/// </summary>
public partial class SettingsPage : ContentPage
{
    private readonly AuthService _authService;
    private readonly NotificationsService _notificationsService;
    private readonly MeditationAudioService _audioService;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="SettingsPage"/> oraz tworzy elementy wizualne z pliku XAML.
    /// Zapisuje referencje do serwisów uwierzytelniania, powiadomień oraz pobierania nagrań audio offline.
    /// </summary>
    /// <param name="authService">Serwis uwierzytelniania obsługujący sprawdzanie sesji i wylogowywanie użytkownika.</param>
    /// <param name="notificationsService">Serwis zarządzający uprawnieniami systemowymi i harmonogramem lokalnych przypomnień.</param>
    /// <param name="audioService">Serwis odpowiedzialny za pobieranie w tle plików MP3 rozważań do pamięci offline.</param>
    public SettingsPage(
        AuthService authService,
        NotificationsService notificationsService,
        MeditationAudioService audioService)
    {
        _authService = authService;
        _notificationsService = notificationsService;
        _audioService = audioService;

        InitializeComponent();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy każdym otwarciu zakładki ustawień.
    /// Odświeża widoczność przycisków konta, bez wywoływania zdarzeń synchronizuje stan przełączników pobierania tekstów i nagrań MP3 oraz weryfikuje aktywność uprawnień do powiadomień.
    /// </summary>
    protected override async void OnAppearing()
    {
        base.OnAppearing();
        IsLogged();

        DownloadSwitch.Toggled -= OnDownloadToggled;
        DownloadSwitch.IsToggled = Preferences.Default.Get("AutoDownloadMeditations", false);
        DownloadSwitch.Toggled += OnDownloadToggled;

        DownloadAudioSwitch.Toggled -= OnDownloadAudioToggled;
        DownloadAudioSwitch.IsToggled = Preferences.Default.Get(MeditationAudioService.AutoDownloadAudioPreferenceKey, false);
        DownloadAudioSwitch.Toggled += OnDownloadAudioToggled;

        LoadReminderTime();
        if (Preferences.Default.Get("RemindersEnabled", false))
        {
            ReminderSwitch.IsEnabled = false;
            try
            {
                SetRemindersEnabled(await _notificationsService.AreRemindersAllowedAsync());
            }
            finally
            {
                ReminderSwitch.IsEnabled = true;
            }
        }
        else
        {
            SetRemindersEnabled(false);
        }
    }

    /// <summary>
    /// Weryfikuje obecność ważnego tokenu sesji użytkownika w <see cref="AuthService"/>.
    /// Dla zalogowanego użytkownika eksponuje kafelki <c>Profile</c> i <c>LogOut</c>, a dla niezalogowanego wyświetla kafelek <c>LogIn</c>.
    /// </summary>
    private async void IsLogged()
    {
        bool hasToken = await _authService.CheckAndSetTokenAsync();

        if (hasToken)
        {
            LogIn.IsVisible = false;
            LogOut.IsVisible = true;
            Profile.IsVisible = true;
        }
        else
        {
            LogIn.IsVisible = true;
            LogOut.IsVisible = false;
            Profile.IsVisible = false;
        }
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka logowania w sekcji konta.
    /// Przekierowuje użytkownika za pomocą nawigacji Shell do strony <c>Login</c>.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka logowania wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void Login_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("Login");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka wylogowania z konta użytkownika.
    /// Usuwa sesję w <see cref="AuthService"/>, informuje użytkownika o wyniku operacji i odświeża widoczność opcji konta na ekranie ustawień.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka wylogowania wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void Logout_Tapped(object sender, TappedEventArgs e)
    {
        bool IsLoggedout = await _authService.Logout();
        if (IsLoggedout)
        {
            await DisplayAlertAsync("Informacja", "Konto zostało pomyślnie wylogowane", "OK");
        }
        else
        {
            await DisplayAlertAsync("BŁĄD", "Wylogowanie nie powiodło się, spróbuj ponownie", "OK");
        }

        IsLogged();
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka profilu zalogowanego użytkownika.
    /// Przekierowuje nawigację Shell do widoku szczegółów konta <c>Profile</c>.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka profilu wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void Profile_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("Profile");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka zmiany motywu kolorystycznego aplikacji.
    /// Przełącza główny tryb jasny i ciemny za pośrednictwem klasy <see cref="ThemeManager"/> i zapisuje wybór w preferencjach.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka zmiany motywu wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private void ThemeTapped(object sender, TappedEventArgs e)
    {
        ThemeManager.SetMainTheme();
    }

    /// <summary>
    /// Obsługuje przełączenie opcji automatycznego zapisywania tekstów rozważań do pamięci offline.
    /// Zapisuje nową wartość flagi <c>AutoDownloadMeditations</c> w preferencjach i po jej włączeniu informuje użytkownika o pobieraniu rozważań na cały miesiąc.
    /// </summary>
    /// <param name="sender">Przełącznik <see cref="Switch"/> sterujący pobieraniem tekstów offline.</param>
    /// <param name="e">Argumenty zdarzenia zawierające nowy stan logiczny przełącznika.</param>
    private async void OnDownloadToggled(object sender, ToggledEventArgs e)
    {
        bool isAllowed = e.Value;
        Preferences.Default.Set("AutoDownloadMeditations", isAllowed);

        if (isAllowed)
        {
            await DisplayAlertAsync("Offline", "Aplikacja pobierze teraz rozważania na cały miesiąc.", "OK");
        }
    }

    /// <summary>
    /// Obsługuje przełączenie opcji automatycznego pobierania nagrań lektorskich MP3 do pamięci podręcznej offline.
    /// Zapisuje preferencję użytkownika, w razie aktywacji od razu zleca w tle pobranie plików audio dla ostatnio otwartej tajemnicy i wyświetla informację o szacowanym rozmiarze paczki.
    /// </summary>
    /// <param name="sender">Przełącznik <see cref="Switch"/> sterujący pobieraniem nagrań audio offline.</param>
    /// <param name="e">Argumenty zdarzenia zawierające nowy stan logiczny przełącznika.</param>
    private async void OnDownloadAudioToggled(object sender, ToggledEventArgs e)
    {
        bool isAllowed = e.Value;
        Preferences.Default.Set(MeditationAudioService.AutoDownloadAudioPreferenceKey, isAllowed);

        if (isAllowed)
        {
            string lastMystery = Preferences.Default.Get("LastMystery", string.Empty);
            int lastDay = Preferences.Default.Get("LastDate", 0);
            if (!string.IsNullOrWhiteSpace(lastMystery))
            {
                _audioService.EnsureMysteryAudioDownloadedInBackground(lastMystery, lastDay);
            }

            await DisplayAlertAsync("Audio offline", "Aplikacja będzie pobierać nagrania audio (32 pliki, ok. 25–35 MB) dla otwartej tajemnicy różańcowej.", "OK");
        }
    }

    /// <summary>
    /// Obsługuje włączenie lub wyłączenie codziennych powiadomień przypominających o modlitwie różańcowej.
    /// Przy wyłączeniu anuluje zaplanowane powiadomienia i resetuje godzinę, natomiast przy włączeniu prosi system o uprawnienia i planuje cotygodniowy harmonogram przypomnień.
    /// </summary>
    /// <param name="sender">Przełącznik <see cref="Switch"/> sterujący aktywnością przypomnień.</param>
    /// <param name="e">Argumenty zdarzenia zawierające docelowy stan przełącznika.</param>
    private async void OnRemindersToggled(object sender, ToggledEventArgs e)
    {
        ReminderSwitch.IsEnabled = false;
        try
        {
            if (!e.Value)
            {
                SetRemindersEnabled(false);
                await _notificationsService.CancelAllReminders();
                Preferences.Default.Remove("ReminderTime");
                LoadReminderTime();
                return;
            }

            bool allowed = await _notificationsService.RequestReminderPermissionAsync();
            SetRemindersEnabled(allowed);
            if (allowed)
            {
                await _notificationsService.ScheduleWeeklyReminders();
            }
            else
            {
                await DisplayAlertAsync("Powiadomienia", "Zezwól na powiadomienia w ustawieniach urządzenia, aby włączyć przypomnienia.", "OK");
            }
        }
        catch (Exception)
        {
            SetRemindersEnabled(false);
            await DisplayAlertAsync("Powiadomienia", "Nie udało się ustawić przypomnień.", "OK");
        }
        finally
        {
            ReminderSwitch.IsEnabled = true;
        }
    }

    /// <summary>
    /// Zapisuje stan aktywności przypomnień w preferencjach oraz aktualizuje przełącznik <c>ReminderSwitch</c> i widoczność sekcji wyboru godziny (<c>ReminderTimeLayout</c>).
    /// Tymczasowo odpina obsługę zdarzenia <c>Toggled</c>, aby uniknąć rekurencyjnego wywołania logiki uprawnień.
    /// </summary>
    /// <param name="enabled">Wartość określająca, czy przypomnienia mają być włączone i widoczne.</param>
    private void SetRemindersEnabled(bool enabled)
    {
        Preferences.Default.Set("RemindersEnabled", enabled);
        ReminderSwitch.Toggled -= OnRemindersToggled;
        ReminderSwitch.IsToggled = enabled;
        ReminderSwitch.Toggled += OnRemindersToggled;
        ReminderTimeLayout.IsVisible = enabled;
    }

    /// <summary>
    /// Odczytuje zapisaną w preferencjach godzinę codziennego przypomnienia (domyślnie <c>20:00</c>) i ustawia ją w kontrolce <c>ReminderTimePicker</c>.
    /// Zabezpiecza ustawienie wartości przed niepotrzebnym wywołaniem zdarzenia <c>TimeSelected</c> podczas inicjalizacji widoku.
    /// </summary>
    private void LoadReminderTime()
    {
        if (!TimeSpan.TryParse(Preferences.Default.Get("ReminderTime", "20:00:00"), out var time))
        {
            time = TimeSpan.FromHours(20);
        }

        ReminderTimePicker.TimeSelected -= OnTimeChanged;
        ReminderTimePicker.SetValue(TimePicker.TimeProperty, time);
        ReminderTimePicker.TimeSelected += OnTimeChanged;
    }

    /// <summary>
    /// Obsługuje zmianę godziny powiadomienia wybranej przez użytkownika w kontrolce <c>ReminderTimePicker</c>.
    /// Anuluje dotychczasowe powiadomienia, zapisuje nowy czas w preferencjach i ponownie planuje harmonogram przypomnień w <see cref="NotificationsService"/>.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="TimePicker"/>, w której zmieniono godzinę przypomnienia.</param>
    /// <param name="e">Argumenty zdarzenia zawierające poprzednią oraz nowo wybraną godzinę.</param>
    private async void OnTimeChanged(object sender, TimeChangedEventArgs e)
    {
        if (!Preferences.Default.Get("RemindersEnabled", false))
        {
            return;
        }

        await _notificationsService.CancelAllReminders();
        Preferences.Default.Set("ReminderTime", e.NewTime.ToString());
        await _notificationsService.ScheduleWeeklyReminders();
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka zgłaszania błędu w ustawieniach aplikacji.
    /// Przekierowuje użytkownika za pomocą nawigacji Shell do strony formularza <c>ReportBug</c>.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka zgłaszania błędów wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void ReportBug_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("ReportBug");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka instrukcji obsługi na ekranie ustawień.
    /// Nawiguje użytkownika do strony przewodnika <see cref="Views.UserGuidePage"/> z opisem funkcji aplikacji.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka instrukcji obsługi wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void UserGuide_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(Views.UserGuidePage));
    }

    /// <summary>
    /// Otwiera w zewnętrznej przeglądarce systemowej aktualną Politykę Prywatności aplikacji.
    /// Dostępna dla wszystkich użytkowników (zalogowanych oraz niezalogowanych).
    /// </summary>
    /// <param name="sender">Kontrolka kafelka polityki prywatności wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void PrivacyPolicy_Tapped(object sender, TappedEventArgs e)
    {
        await Launcher.Default.OpenAsync("https://info.rosaryapi.pl/#prywatnosc");
    }

    /// <summary>
    /// Otwiera w zewnętrznej przeglądarce systemowej aktualny Regulamin korzystania z aplikacji.
    /// Dostępny dla wszystkich użytkowników (zalogowanych oraz niezalogowanych).
    /// </summary>
    /// <param name="sender">Kontrolka kafelka regulaminu wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void Terms_Tapped(object sender, TappedEventArgs e)
    {
        await Launcher.Default.OpenAsync("https://info.rosaryapi.pl/#regulamin");
    }

    /// <summary>
    /// Obsługuje dotknięcie kafelka „O aplikacji” na ekranie ustawień.
    /// Nawiguje użytkownika do strony <see cref="Views.AboutPage"/> z informacjami o twórcach, źródłach treści i licencjach.
    /// </summary>
    /// <param name="sender">Kontrolka kafelka „O aplikacji” wywołująca zdarzenie.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia kontrolki.</param>
    private async void About_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync(nameof(Views.AboutPage));
    }
}
