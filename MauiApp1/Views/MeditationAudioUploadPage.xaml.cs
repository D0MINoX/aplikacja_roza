using MauiApp1.Models;
using MauiApp1.Services;
using Microsoft.Maui.Controls.Shapes;
using Plugin.Maui.Audio;

namespace MauiApp1.Views;

/// <summary>
/// Strona panelu administracyjnego umożliwiająca przegląd stanu nagrań audio MP3 dla każdej tajemnicy różańcowej
/// oraz przesyłanie lub nadpisywanie plików MP3 na serwerze dla wybranego dnia cyklu (0–31).
/// Udostępnia również lokalny odsłuch wybranego pliku przed wysłaniem oraz automatyczne odświeżenie lokalnej pamięci podręcznej offline.
/// </summary>
public partial class MeditationAudioUploadPage : ContentPage
{
    private const long MaxAudioFileBytes = 52_428_800; // 50 MB

    private readonly AdminService _adminService;
    private readonly MeditationAudioService _audioService;
    private readonly IAudioManager _audioManager;

    private MeditationAudioMysteryStatus? _currentMysteryStatus;
    private FileResult? _selectedFile;
    private long _selectedFileSize;
    private IAudioPlayer? _previewPlayer;
    private Stream? _previewStream;
    private bool _isBusy;

    /// <summary>
    /// Inicjalizuje nową instancję strony <see cref="MeditationAudioUploadPage"/> oraz wypełnia listy wyboru 20 tajemnic i 32 dni cyklu (0–31).
    /// </summary>
    /// <param name="adminService">Serwis administracyjny komunikujący się z endpointami statusu oraz przesyłania nagrań audio.</param>
    /// <param name="audioService">Serwis lokalnej pamięci podręcznej audio pozwalający unieważnić stary plik po podmianie.</param>
    /// <param name="audioManager">Menedżer audio biblioteki <c>Plugin.Maui.Audio</c> umożliwiający lokalny odsłuch wybranego pliku przed wysłaniem.</param>
    public MeditationAudioUploadPage(
        AdminService adminService,
        MeditationAudioService audioService,
        IAudioManager audioManager)
    {
        _adminService = adminService;
        _audioService = audioService;
        _audioManager = audioManager;

        InitializeComponent();

        MysteryPicker.ItemsSource = MeditationAudioService.MysteryTitles.ToList();
        DayPicker.ItemsSource = Enumerable.Range(0, 32)
            .Select(FormatDayOption)
            .ToList();
    }

    /// <summary>
    /// Metoda cyklu życia wywoływana przy opuszczaniu strony; zatrzymuje i zwalnia ewentualny lokalny odtwarzacz podglądu audio.
    /// </summary>
    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        StopPreviewPlayback();
    }

    /// <summary>
    /// Obsługuje zmianę wybranej tajemnicy różańcowej, pobierając z serwera aktualny stan wszystkich 32 plików audio tej tajemnicy.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="Picker"/> wyboru tajemnicy.</param>
    /// <param name="e">Argumenty zdarzenia zmiany zaznaczenia.</param>
    private async void OnMysteryChanged(object sender, EventArgs e)
    {
        UpdateUploadButtonState();
        if (MysteryPicker.SelectedItem is not string selectedMystery)
        {
            return;
        }

        await LoadMysteryStatusAsync(selectedMystery);
    }

    /// <summary>
    /// Obsługuje zmianę wybranego numeru dnia (0–31) i aktualizuje podsumowanie stanu pliku na serwerze oraz podświetlenie kafelka w siatce dni.
    /// </summary>
    /// <param name="sender">Kontrolka <see cref="Picker"/> wyboru dnia.</param>
    /// <param name="e">Argumenty zdarzenia zmiany zaznaczenia.</param>
    private void OnDayChanged(object sender, EventArgs e)
    {
        UpdateSelectedDayStatusView();
        RenderDaysStatusGrid();
        UpdateUploadButtonState();
    }

    /// <summary>
    /// Pobiera z serwera API wykaz obecności plików MP3 (dni 0–31) dla wskazanej tajemnicy i aktualizuje widok przeglądu.
    /// </summary>
    /// <param name="mysteryTitle">Pełna nazwa tajemnicy różańcowej.</param>
    /// <returns>Zadanie asynchroniczne reprezentujące odświeżenie danych statusu z serwera.</returns>
    private async Task LoadMysteryStatusAsync(string mysteryTitle)
    {
        SetBusy(true, "Sprawdzanie plików na serwerze...");
        try
        {
            var result = await _adminService.GetMysteryAudioStatusAsync(mysteryTitle);
            if (result.isSuccess && result.Data != null)
            {
                _currentMysteryStatus = result.Data;
                OverviewCard.IsVisible = true;
                OverviewCountLabel.Text = $"{result.Data.UploadedCount} / {result.Data.TotalCount}";
                RenderDaysStatusGrid();
                UpdateSelectedDayStatusView();
            }
            else
            {
                _currentMysteryStatus = null;
                OverviewCard.IsVisible = false;
                ServerFileStatusTitle.Text = "Nie udało się pobrać statusu z serwera.";
                ServerFileStatusDetail.Text = result.ErrorMessage ?? string.Empty;
                ServerFileStatusDetail.IsVisible = !string.IsNullOrWhiteSpace(result.ErrorMessage);
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>
    /// Aktualizuje panel informacyjny prezentujący, czy dla wybranej tajemnicy i dnia istnieje już nagranie MP3 na serwerze, jego rozmiar oraz datę modyfikacji.
    /// </summary>
    private void UpdateSelectedDayStatusView()
    {
        if (MysteryPicker.SelectedItem is not string)
        {
            ServerFileStatusTitle.Text = "Wybierz tajemnicę i dzień, aby sprawdzić stan na serwerze.";
            ServerFileStatusDetail.IsVisible = false;
            return;
        }

        if (DayPicker.SelectedIndex < 0)
        {
            ServerFileStatusTitle.Text = "Wybierz dzień (0–31), aby zobaczyć szczegóły pliku.";
            ServerFileStatusDetail.IsVisible = false;
            return;
        }

        int day = DayPicker.SelectedIndex;
        var dayStatus = _currentMysteryStatus?.Days.FirstOrDefault(d => d.Day == day);
        if (dayStatus == null)
        {
            ServerFileStatusTitle.Text = $"Plik docelowy: dzien_{day:D2}.mp3";
            ServerFileStatusDetail.IsVisible = false;
            return;
        }

        if (dayStatus.Exists)
        {
            string localTime = dayStatus.LastModifiedUtc.HasValue
                ? dayStatus.LastModifiedUtc.Value.ToLocalTime().ToString("dd.MM.yyyy HH:mm")
                : "nieznana data";
            ServerFileStatusTitle.Text = $"Na serwerze istnieje plik {dayStatus.FileName}";
            ServerFileStatusDetail.Text = $"Rozmiar: {FormatFileSize(dayStatus.SizeBytes)} • Ostatnia zmiana: {localTime} (wysłanie nadpisze plik)";
            ServerFileStatusDetail.IsVisible = true;
        }
        else
        {
            ServerFileStatusTitle.Text = $"Brak pliku {dayStatus.FileName} na serwerze";
            ServerFileStatusDetail.Text = "Możesz wgrać nowe nagranie MP3 dla tego dnia.";
            ServerFileStatusDetail.IsVisible = true;
        }
    }

    /// <summary>
    /// Generuje kompaktowe kafelki dni (00–31) w kontenerze <c>DaysStatusGrid</c>, wizualnie odróżniając dni z wgranym plikiem MP3, brakujące oraz aktualnie zaznaczony dzień.
    /// </summary>
    private void RenderDaysStatusGrid()
    {
        DaysStatusGrid.Children.Clear();
        if (_currentMysteryStatus == null)
        {
            return;
        }

        int selectedDay = DayPicker.SelectedIndex;

        foreach (var dayInfo in _currentMysteryStatus.Days)
        {
            bool isSelected = dayInfo.Day == selectedDay;
            var badge = new Border
            {
                WidthRequest = 44,
                HeightRequest = 38,
                Margin = new Thickness(3),
                StrokeThickness = isSelected ? 2 : 1,
                StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10) }
            };

            if (isSelected)
            {
                badge.SetDynamicResource(Border.BackgroundColorProperty, "Tertiary");
                badge.SetDynamicResource(Border.StrokeProperty, "Text");
            }
            else if (dayInfo.Exists)
            {
                badge.SetDynamicResource(Border.BackgroundColorProperty, "Secondary");
                badge.SetDynamicResource(Border.StrokeProperty, "Tertiary");
            }
            else
            {
                badge.SetDynamicResource(Border.BackgroundColorProperty, "Primary");
                badge.SetDynamicResource(Border.StrokeProperty, "Accent");
                badge.Opacity = 0.65;
            }

            var label = new Label
            {
                Text = dayInfo.Day == 0 ? "Wpr" : dayInfo.Day == 31 ? "Dod" : dayInfo.Day.ToString("D2"),
                FontSize = 12,
                FontAttributes = isSelected || dayInfo.Exists ? FontAttributes.Bold : FontAttributes.None,
                HorizontalOptions = LayoutOptions.Center,
                VerticalOptions = LayoutOptions.Center
            };

            if (isSelected)
            {
                label.TextColor = Colors.White;
            }
            else
            {
                label.SetDynamicResource(Label.TextColorProperty, dayInfo.Exists ? "Text" : "FadedText");
            }

            badge.Content = label;

            int capturedDay = dayInfo.Day;
            var tap = new TapGestureRecognizer();
            tap.Tapped += (s, e) => DayPicker.SelectedIndex = capturedDay;
            badge.GestureRecognizers.Add(tap);

            DaysStatusGrid.Children.Add(badge);
        }
    }

    /// <summary>
    /// Otwiera systemowe okno wyboru pliku i pozwala administratorowi wskazać lokalny plik <c>.mp3</c> przeznaczony do wysłania na serwer.
    /// Weryfikuje rozszerzenie oraz maksymalny dopuszczalny rozmiar (50 MB) i uaktywnia przycisk lokalnego odsłuchu.
    /// </summary>
    /// <param name="sender">Przycisk wyboru pliku MP3.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void PickFile_Clicked(object sender, EventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        try
        {
            var mp3FileType = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.WinUI, new[] { ".mp3" } },
                { DevicePlatform.Android, new[] { "audio/mpeg", "audio/mp3" } },
                { DevicePlatform.iOS, new[] { "public.mp3" } },
                { DevicePlatform.MacCatalyst, new[] { "public.mp3" } }
            });

            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Wybierz nagranie MP3 dla tajemnicy",
                FileTypes = mp3FileType
            });

            if (result == null)
            {
                return;
            }

            if (!result.FileName.EndsWith(".mp3", StringComparison.OrdinalIgnoreCase))
            {
                await DisplayAlertAsync("Nieprawidłowy format", "Wybierz plik z rozszerzeniem .mp3.", "OK");
                return;
            }

            long fileSize = 0;
            await using (var stream = await result.OpenReadAsync())
            {
                if (stream.CanSeek)
                {
                    fileSize = stream.Length;
                }
            }

            if (fileSize > MaxAudioFileBytes)
            {
                await DisplayAlertAsync("Plik za duży", "Maksymalny rozmiar nagrania MP3 to 50 MB.", "OK");
                return;
            }

            StopPreviewPlayback();
            _selectedFile = result;
            _selectedFileSize = fileSize;

            SelectedFileLabel.Text = result.FileName;
            SelectedFileSizeLabel.Text = fileSize > 0
                ? $"Rozmiar: {FormatFileSize(fileSize)} • Gotowy do wysłania"
                : "Plik wybrany • Gotowy do wysłania";
            PreviewButton.IsVisible = true;
            PreviewButton.Text = "▶ Odsłuchaj";
            UpdateUploadButtonState();
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd wyboru pliku", $"Nie udało się otworzyć pliku: {ex.Message}", "OK");
        }
    }

    /// <summary>
    /// Odtwarza lub zatrzymuje lokalny podgląd wybranego z dysku pliku MP3 przed wysłaniem go na serwer.
    /// </summary>
    /// <param name="sender">Przycisk odsłuchu pliku.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void PreviewAudio_Clicked(object sender, EventArgs e)
    {
        if (_selectedFile == null)
        {
            return;
        }

        if (_previewPlayer != null && _previewPlayer.IsPlaying)
        {
            StopPreviewPlayback();
            return;
        }

        try
        {
            StopPreviewPlayback();
            _previewStream = await _selectedFile.OpenReadAsync();
            _previewPlayer = _audioManager.CreatePlayer(_previewStream);
            _previewPlayer.PlaybackEnded += (s, args) =>
            {
                MainThread.BeginInvokeOnMainThread(StopPreviewPlayback);
            };
            _previewPlayer.Play();
            PreviewButton.Text = "■ Zatrzymaj";
        }
        catch (Exception ex)
        {
            StopPreviewPlayback();
            await DisplayAlertAsync("Błąd odtwarzania", $"Nie udało się odsłuchać pliku: {ex.Message}", "OK");
        }
    }

    /// <summary>
    /// Potwierdza operację z administratorem, przesyła wybrany plik MP3 na serwer przez <see cref="AdminService.UploadMeditationAudioAsync"/>,
    /// usuwa nieaktualną kopię z lokalnego cache aplikacji i odświeża listę statusów tajemnicy.
    /// </summary>
    /// <param name="sender">Przycisk wysłania pliku audio na serwer.</param>
    /// <param name="e">Argumenty zdarzenia kliknięcia przycisku.</param>
    private async void Upload_Clicked(object sender, EventArgs e)
    {
        if (_isBusy || _selectedFile == null || MysteryPicker.SelectedItem is not string mysteryTitle || DayPicker.SelectedIndex < 0)
        {
            return;
        }

        int day = DayPicker.SelectedIndex;
        bool willOverwrite = _currentMysteryStatus?.Days.Any(d => d.Day == day && d.Exists) == true;
        string actionHint = willOverwrite
            ? $"Istniejący plik dzien_{day:D2}.mp3 na serwerze zostanie nadpisany."
            : $"Zostanie utworzony nowy plik dzien_{day:D2}.mp3 na serwerze.";

        bool confirm = await DisplayAlertAsync(
            "Potwierdź wysłanie audio",
            $"Tajemnica: {mysteryTitle}\nDzień: {FormatDayOption(day)}\nPlik: {_selectedFile.FileName}\n\n{actionHint}",
            "Wyślij",
            "Anuluj");

        if (!confirm)
        {
            return;
        }

        StopPreviewPlayback();
        SetBusy(true, "Wysyłanie pliku MP3 na serwer...");
        try
        {
            await using var fileStream = await _selectedFile.OpenReadAsync();
            var uploadResult = await _adminService.UploadMeditationAudioAsync(
                mysteryTitle,
                day,
                fileStream,
                _selectedFile.FileName);

            if (uploadResult.isSuccess)
            {
                _audioService.InvalidateCachedAudio(mysteryTitle, day);
                await DisplayAlertAsync(
                    "Wysłano",
                    $"Nagranie dla tajemnicy \"{mysteryTitle}\" ({FormatDayOption(day)}) zostało zapisane na serwerze.",
                    "OK");

                _selectedFile = null;
                _selectedFileSize = 0;
                SelectedFileLabel.Text = "Nie wybrano jeszcze pliku MP3";
                SelectedFileSizeLabel.Text = "Obsługiwany format: .mp3 (maksymalnie 50 MB)";
                PreviewButton.IsVisible = false;
                UpdateUploadButtonState();

                await LoadMysteryStatusAsync(mysteryTitle);
            }
            else
            {
                await DisplayAlertAsync("Błąd wysyłania", uploadResult.ErrorMessage ?? "Nie udało się zapisać pliku na serwerze.", "OK");
            }
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Błąd", $"Wystąpił problem podczas wysyłania pliku: {ex.Message}", "OK");
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>
    /// Zatrzymuje lokalne odtwarzanie podglądu i zwalnia powiązane zasoby strumienia oraz odtwarzacza.
    /// </summary>
    private void StopPreviewPlayback()
    {
        try
        {
            if (_previewPlayer != null)
            {
                if (_previewPlayer.IsPlaying)
                {
                    _previewPlayer.Stop();
                }

                _previewPlayer.Dispose();
                _previewPlayer = null;
            }

            _previewStream?.Dispose();
            _previewStream = null;
            PreviewButton.Text = "▶ Odsłuchaj";
        }
        catch
        {
        }
    }

    /// <summary>
    /// Przełącza stan zajętości formularza, blokując przyciski akcji i wyświetlając wskaźnik aktywności z podanym opisem.
    /// </summary>
    /// <param name="isBusy">Określa, czy trwa operacja sieciowa.</param>
    /// <param name="message">Komunikat wyświetlany obok wskaźnika ładowania.</param>
    private void SetBusy(bool isBusy, string message = "Przetwarzanie...")
    {
        _isBusy = isBusy;
        BusyPanel.IsVisible = isBusy;
        BusyIndicator.IsRunning = isBusy;
        BusyLabel.Text = message;
        PickFileButton.IsEnabled = !isBusy;
        MysteryPicker.IsEnabled = !isBusy;
        DayPicker.IsEnabled = !isBusy;
        UpdateUploadButtonState();
    }

    /// <summary>
    /// Aktualizuje dostępność przycisku wysyłki w zależności od kompletności formularza (tajemnica, dzień, plik MP3) i braku aktywnej operacji.
    /// </summary>
    private void UpdateUploadButtonState()
    {
        UploadButton.IsEnabled = !_isBusy
            && MysteryPicker.SelectedItem != null
            && DayPicker.SelectedIndex >= 0
            && _selectedFile != null;
    }

    /// <summary>
    /// Formatuje numer dnia cyklu (0–31) na czytelną polską etykietę w liście wyboru.
    /// </summary>
    /// <param name="day">Numer dnia w zakresie 0–31.</param>
    /// <returns>Czytelna nazwa dnia (np. <c>0 — Wprowadzenie</c>, <c>15 — Dzień 15</c>, <c>31 — Dodatek</c>).</returns>
    private static string FormatDayOption(int day)
    {
        return day switch
        {
            0 => "0 — Wprowadzenie",
            31 => "31 — Dodatek",
            _ => $"{day} — Dzień {day}"
        };
    }

    /// <summary>
    /// Formatuje rozmiar pliku podany w bajtach do czytelnej postaci (B, KB lub MB).
    /// </summary>
    /// <param name="bytes">Rozmiar pliku w bajtach.</param>
    /// <returns>Sformatowany ciąg znaków reprezentujący rozmiar pliku.</returns>
    private static string FormatFileSize(long bytes)
    {
        if (bytes >= 1_048_576)
        {
            return $"{bytes / 1_048_576.0:F2} MB";
        }

        if (bytes >= 1024)
        {
            return $"{bytes / 1024.0:F1} KB";
        }

        return $"{bytes} B";
    }

    /// <summary>
    /// Obsługuje dotknięcie przycisku powrotu w nagłówku i cofa nawigację Shell do panelu administracyjnego.
    /// </summary>
    /// <param name="sender">Kontrolka przycisku Wstecz.</param>
    /// <param name="e">Argumenty zdarzenia dotknięcia.</param>
    private async void BackButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("..", false);
    }
}
