using MauiApp1.Models;
using MauiApp1.Services;
using System.Collections.ObjectModel;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace MauiApp1.Views;

/// <summary>
/// Ekran wspólnego czatu w stylu komunikatora (Messenger) przeznaczony wyłącznie dla zelatorów głównych (rola 1) oraz administratorów (rola 0).
/// Obsługuje dymki wyrównane odpowiednio do lewej i prawej krawędzi, separatory dat, dolne pole wpisywania wiadomości,
/// automatyczne odświeżanie w tle (polling przyrostowy) oraz moderację (kopiowanie, usuwanie, zgłaszanie treści).
/// </summary>
public partial class LeaderChatPage : ContentPage
{
    private readonly LeaderChatService _chatService;
    private readonly AuthService _authService;
    private readonly ObservableCollection<LeaderChatMessage> _messages = new();

    private IDispatcherTimer? _pollTimer;
    private int _currentUserId;
    private int _currentUserRole = 5;
    private int _lastMessageId;
    private bool _isLoading;
    private bool _isSending;

    private Color _myBubbleBg = Colors.RoyalBlue;
    private Color _myBubbleText = Colors.White;
    private Color _myBubbleTime = Color.FromArgb("#CCFFFFFF");
    private Color _otherBubbleBg = Color.FromArgb("#ECEEF2");
    private Color _otherBubbleText = Color.FromArgb("#1F1F1F");
    private Color _otherBubbleTime = Color.FromArgb("#991F1F1F");

    public LeaderChatPage(LeaderChatService chatService, AuthService authService)
    {
        InitializeComponent();
        _chatService = chatService;
        _authService = authService;
        ChatList.ItemsSource = _messages;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        ApplyThemePalette();

        if (string.IsNullOrEmpty(_authService.Token))
        {
            await _authService.CheckAndSetTokenAsync();
        }

        if (!ReadCurrentUserFromToken() || (_currentUserRole != 0 && _currentUserRole != 1))
        {
            await DisplayAlertAsync("Brak dostępu", "Czat jest dostępny wyłącznie dla zelatorów głównych i administratorów.", "OK");
            await Shell.Current.GoToAsync("..", false);
            return;
        }

        await LoadFullHistoryAsync(scrollToBottom: true);
        StartPolling();
    }

    protected override void OnDisappearing()
    {
        StopPolling();
        base.OnDisappearing();
    }

    /// <summary>
    /// Dobiera kontrastowe kolory dymków i pola wpisywania odpowiednio do aktualnego motywu (jasny/ciemny oraz wybrana część różańca).
    /// </summary>
    private void ApplyThemePalette()
    {
        bool isDark = Preferences.Get("app_main_theme", false);
        var resources = Application.Current?.Resources;

        Color tertiary = resources != null && resources.TryGetValue("Tertiary", out object? tObj) && tObj is Color tCol
            ? tCol
            : Color.FromArgb("#4750DD");
        Color textColor = resources != null && resources.TryGetValue("Text", out object? txtObj) && txtObj is Color txtCol
            ? txtCol
            : (isDark ? Color.FromArgb("#F1F1F1") : Color.FromArgb("#1F1F1F"));
        Color fadedColor = resources != null && resources.TryGetValue("FadedText", out object? fadObj) && fadObj is Color fadCol
            ? fadCol
            : (isDark ? Color.FromArgb("#AAF1F1F1") : Color.FromArgb("#AA1F1F1F"));

        _myBubbleBg = tertiary;
        double luminance = 0.299 * tertiary.Red + 0.587 * tertiary.Green + 0.114 * tertiary.Blue;
        bool useDarkTextOnMyBubble = luminance > 0.62;

        _myBubbleText = useDarkTextOnMyBubble ? Color.FromArgb("#1F1F1F") : Colors.White;
        _myBubbleTime = useDarkTextOnMyBubble ? Color.FromArgb("#AA1F1F1F") : Color.FromArgb("#CCFFFFFF");

        _otherBubbleBg = isDark ? Color.FromArgb("#23252B") : Color.FromArgb("#EBEEF3");
        _otherBubbleText = textColor;
        _otherBubbleTime = fadedColor;

        InputPillBorder.BackgroundColor = isDark ? Color.FromArgb("#1A1C21") : Color.FromArgb("#F2F4F8");
        InputPillBorder.Stroke = isDark ? Color.FromArgb("#3A3D47") : Color.FromArgb("#D4D9E2");

        SendIconPath.Fill = new SolidColorBrush(_myBubbleText);
        SendSpinner.Color = _myBubbleText;
        UpdateSendButtonState();
    }

    private bool ReadCurrentUserFromToken()
    {
        if (string.IsNullOrWhiteSpace(_authService.Token))
        {
            return false;
        }

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var jwt = handler.ReadJwtToken(_authService.Token);
            var idClaim = jwt.Claims.FirstOrDefault(c => c.Type == "nameid" || c.Type == ClaimTypes.NameIdentifier);
            var roleClaim = jwt.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);

            if (idClaim != null && int.TryParse(idClaim.Value, out int parsedId) && parsedId > 0)
            {
                _currentUserId = parsedId;
                _currentUserRole = int.TryParse(roleClaim?.Value, out int parsedRole) ? parsedRole : 5;
                return true;
            }
        }
        catch
        {
            // Błąd odczytu tokenu
        }

        return false;
    }

    private void StartPolling()
    {
        StopPolling();
        _pollTimer = Dispatcher.CreateTimer();
        _pollTimer.Interval = TimeSpan.FromSeconds(4);
        _pollTimer.Tick += async (_, _) => await PollNewMessagesAsync();
        _pollTimer.Start();
    }

    private void StopPolling()
    {
        if (_pollTimer != null)
        {
            _pollTimer.Stop();
            _pollTimer = null;
        }
    }

    private async Task LoadFullHistoryAsync(bool scrollToBottom)
    {
        if (_isLoading)
        {
            return;
        }

        _isLoading = true;
        try
        {
            var result = await _chatService.GetMessagesAsync(afterId: 0, limit: 150);
            if (!result.IsSuccess)
            {
                if (_messages.Count == 0 && !string.IsNullOrWhiteSpace(result.ErrorMessage))
                {
                    EmptyStateTitle.Text = "Nie udało się pobrać czatu";
                    EmptyStateSubtitle.Text = result.ErrorMessage;
                }
                return;
            }

            EmptyStateTitle.Text = "Brak wiadomości na czacie";
            EmptyStateSubtitle.Text = "Napisz pierwszą wiadomość poniżej, aby rozpocząć rozmowę z pozostałymi zelatorami głównymi i administratorami.";

            _messages.Clear();
            LeaderChatMessage? previous = null;
            foreach (var msg in result.Data)
            {
                DecorateMessage(msg, previous);
                _messages.Add(msg);
                previous = msg;
            }

            _lastMessageId = _messages.Count > 0 ? _messages[^1].Id : 0;

            if (scrollToBottom && _messages.Count > 0)
            {
                ScrollToBottom(animate: false);
            }
        }
        finally
        {
            _isLoading = false;
            ChatRefreshView.IsRefreshing = false;
        }
    }

    private async Task PollNewMessagesAsync()
    {
        if (_isLoading || _isSending)
        {
            return;
        }

        try
        {
            var result = await _chatService.GetMessagesAsync(afterId: _lastMessageId, limit: 100);
            if (!result.IsSuccess || result.Data.Count == 0)
            {
                return;
            }

            bool addedAny = false;
            LeaderChatMessage? previous = _messages.Count > 0 ? _messages[^1] : null;

            foreach (var msg in result.Data)
            {
                if (_messages.Any(existing => existing.Id == msg.Id))
                {
                    continue;
                }

                DecorateMessage(msg, previous);
                _messages.Add(msg);
                previous = msg;
                addedAny = true;
            }

            if (addedAny)
            {
                _lastMessageId = _messages[^1].Id;
                ScrollToBottom(animate: true);
            }
        }
        catch
        {
            // Ignoruj chwilowe problemy sieciowe podczas odświeżania w tle
        }
    }

    private void DecorateMessage(LeaderChatMessage msg, LeaderChatMessage? previous)
    {
        msg.IsMine = msg.AuthorUserId == _currentUserId;
        msg.CanDelete = _currentUserRole == 0 || msg.IsMine;

        bool newDay = previous == null || previous.CreatedAt.Date != msg.CreatedAt.Date;
        msg.ShowDateHeader = newDay;
        msg.DateHeaderText = newDay ? FormatDateHeader(msg.CreatedAt.Date) : string.Empty;

        bool sameAuthorSoon = previous != null
            && !newDay
            && previous.AuthorUserId == msg.AuthorUserId
            && (msg.CreatedAt - previous.CreatedAt).TotalMinutes <= 10;

        msg.ShowAuthorHeader = !msg.IsMine && !sameAuthorSoon;

        if (msg.IsMine)
        {
            msg.BubbleBackgroundColor = _myBubbleBg;
            msg.BubbleTextColor = _myBubbleText;
            msg.BubbleTimeColor = _myBubbleTime;
        }
        else
        {
            msg.BubbleBackgroundColor = _otherBubbleBg;
            msg.BubbleTextColor = _otherBubbleText;
            msg.BubbleTimeColor = _otherBubbleTime;
        }
    }

    private static string FormatDateHeader(DateTime date)
    {
        var today = DateTime.Today;
        if (date == today)
        {
            return "Dzisiaj";
        }

        if (date == today.AddDays(-1))
        {
            return "Wczoraj";
        }

        return date.ToString("dd.MM.yyyy");
    }

    private void ScrollToBottom(bool animate)
    {
        if (_messages.Count == 0)
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (_messages.Count > 0)
            {
                ChatList.ScrollTo(_messages.Count - 1, position: ScrollToPosition.End, animate: animate);
            }
        });
    }

    private void MessageInput_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateSendButtonState();
    }

    private void UpdateSendButtonState()
    {
        bool hasText = !string.IsNullOrWhiteSpace(MessageInput.Text);
        SendButtonBorder.Opacity = (_isSending || hasText) ? 1.0 : 0.45;
        SendIconPath.IsVisible = !_isSending;
        SendSpinner.IsVisible = _isSending;
        SendSpinner.IsRunning = _isSending;
    }

    private async void SendButton_Tapped(object sender, TappedEventArgs e)
    {
        if (_isSending)
        {
            return;
        }

        string body = MessageInput.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(body))
        {
            return;
        }

        _isSending = true;
        UpdateSendButtonState();
        try
        {
            var result = await _chatService.SendMessageAsync(body);
            if (!result.IsSuccess)
            {
                await DisplayAlertAsync("Nie udało się wysłać", result.ErrorMessage ?? "Spróbuj ponownie.", "OK");
                return;
            }

            MessageInput.Text = string.Empty;

            if (result.Message != null && !_messages.Any(m => m.Id == result.Message.Id))
            {
                LeaderChatMessage? previous = _messages.Count > 0 ? _messages[^1] : null;
                DecorateMessage(result.Message, previous);
                _messages.Add(result.Message);
                _lastMessageId = Math.Max(_lastMessageId, result.Message.Id);
                ScrollToBottom(animate: true);
            }
            else
            {
                await PollNewMessagesAsync();
            }
        }
        finally
        {
            _isSending = false;
            UpdateSendButtonState();
        }
    }

    private async void MessageBubble_Tapped(object sender, TappedEventArgs e)
    {
        if (e.Parameter is not LeaderChatMessage msg)
        {
            return;
        }

        var actions = new List<string> { "Kopiuj treść" };
        if (msg.CanDelete)
        {
            actions.Add("Usuń wiadomość");
        }
        if (!msg.IsMine)
        {
            actions.Add("Zgłoś wiadomość");
        }

        string header = msg.IsMine
            ? $"Twoja wiadomość ({msg.CreatedAt:dd.MM HH:mm})"
            : $"{msg.AuthorHeaderText} ({msg.CreatedAt:dd.MM HH:mm})";

        string? choice = await DisplayActionSheetAsync(header, "Anuluj", null, actions.ToArray());

        if (choice == "Kopiuj treść")
        {
            await Clipboard.Default.SetTextAsync(msg.MessageBody);
        }
        else if (choice == "Usuń wiadomość")
        {
            bool confirmed = await DisplayAlertAsync(
                "Usuń wiadomość",
                "Czy na pewno chcesz usunąć tę wiadomość z czatu?",
                "Usuń",
                "Anuluj");

            if (!confirmed)
            {
                return;
            }

            var deleteResult = await _chatService.DeleteMessageAsync(msg.Id);
            if (deleteResult.IsSuccess)
            {
                await LoadFullHistoryAsync(scrollToBottom: false);
            }
            else
            {
                await DisplayAlertAsync("Błąd", deleteResult.ErrorMessage ?? "Nie udało się usunąć wiadomości.", "OK");
            }
        }
        else if (choice == "Zgłoś wiadomość")
        {
            bool confirmed = await DisplayAlertAsync(
                "Zgłoś wiadomość",
                "Czy chcesz przejść do formularza zgłoszenia tej wiadomości administratorowi?",
                "Przejdź",
                "Anuluj");

            if (confirmed)
            {
                await Shell.Current.GoToAsync("ReportBug");
            }
        }
    }

    private async void ChatRefreshView_Refreshing(object sender, EventArgs e)
    {
        await LoadFullHistoryAsync(scrollToBottom: false);
    }

    private async void RefreshButton_Tapped(object sender, TappedEventArgs e)
    {
        await LoadFullHistoryAsync(scrollToBottom: true);
    }

    private async void BackButton_Tapped(object sender, TappedEventArgs e)
    {
        await Shell.Current.GoToAsync("..", false);
    }
}
