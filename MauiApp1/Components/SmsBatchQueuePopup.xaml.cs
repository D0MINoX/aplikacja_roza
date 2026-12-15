using CommunityToolkit.Maui.Views;
using MauiApp1.Services;
using Microsoft.Maui.Controls.Shapes;

namespace MauiApp1.Components;

/// <summary>
/// Modalna kolejka wysyłki SMS pogrupowana po różach różańcowych.
/// Po wysłaniu każdej paczki w systemowej aplikacji Wiadomości i powrocie do aplikacji pozwala bezpiecznie przejść do kolejnej róży bez utraty postępu.
/// </summary>
public partial class SmsBatchQueuePopup : Popup
{
    private readonly SmsBatchSession _session;
    private bool _isLaunchingSms;

    public SmsBatchQueuePopup(SmsBatchSession session)
    {
        InitializeComponent();
        _session = session;
        RefreshUi();
    }

    private void RefreshUi()
    {
        int totalBatches = _session.Batches.Count;
        int sentBatches = _session.SentCount;
        int totalPhones = _session.TotalRecipients;

        ProgressLabel.Text = $"Wysłano: {sentBatches} / {totalBatches} paczek ({totalPhones} numerów)";

        var nextBatch = _session.Batches.FirstOrDefault(b => !b.IsSent);
        if (nextBatch != null)
        {
            PrimaryActionLabel.Text = $"Wyślij: {nextBatch.RosaryName} ({FormatPhoneCount(nextBatch.PhoneNumbers.Count)})";
            HintLabel.Text = "Kliknij poniżej, wyślij SMS w systemowych Wiadomościach i wróć tutaj po kolejną różę.";
            ClearQueueLabel.IsVisible = true;
        }
        else
        {
            PrimaryActionLabel.Text = "Gotowe — zamknij";
            HintLabel.Text = "Wszystkie paczki SMS zostały otwarte do wysyłki.";
            ClearQueueLabel.IsVisible = false;
            SmsBatchQueueStore.Clear();
        }

        BatchesContainer.BatchBegin();
        try
        {
            BatchesContainer.Children.Clear();
            foreach (var batch in _session.Batches)
            {
                BatchesContainer.Children.Add(CreateBatchRow(batch, ReferenceEquals(batch, nextBatch)));
            }
        }
        finally
        {
            BatchesContainer.BatchCommit();
        }
    }

    private Border CreateBatchRow(SmsBatchItem batch, bool isNext)
    {
        var border = new Border
        {
            Padding = new Thickness(12, 10),
            StrokeThickness = isNext ? 2 : 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10) },
            Opacity = batch.IsSent ? 0.65 : 1.0
        };
        border.SetDynamicResource(Border.BackgroundColorProperty, isNext ? "Secondary" : "Primary");
        border.SetDynamicResource(Border.StrokeProperty, isNext ? "Tertiary" : "Accent");

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitionCollection
            {
                new ColumnDefinition(GridLength.Star),
                new ColumnDefinition(GridLength.Auto)
            },
            ColumnSpacing = 10
        };

        var infoStack = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        var nameLabel = new Label
        {
            Text = batch.RosaryName,
            FontSize = 14,
            FontAttributes = isNext ? FontAttributes.Bold : FontAttributes.None,
            LineBreakMode = LineBreakMode.WordWrap
        };
        nameLabel.SetDynamicResource(Label.TextColorProperty, "Text");

        var countLabel = new Label
        {
            Text = FormatPhoneCount(batch.PhoneNumbers.Count),
            FontSize = 12
        };
        countLabel.SetDynamicResource(Label.TextColorProperty, "FadedText");

        infoStack.Add(nameLabel);
        infoStack.Add(countLabel);

        var statusLabel = new Label
        {
            Text = batch.IsSent ? "✓ Wysłano" : "Wyślij",
            FontSize = 13,
            FontAttributes = FontAttributes.Bold,
            VerticalOptions = LayoutOptions.Center
        };
        statusLabel.SetDynamicResource(Label.TextColorProperty, batch.IsSent ? "FadedText" : "Text");

        grid.Add(infoStack, 0, 0);
        grid.Add(statusLabel, 1, 0);
        border.Content = grid;

        var capturedBatch = batch;
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (s, e) => await SendBatchAsync(capturedBatch);
        border.GestureRecognizers.Add(tap);

        return border;
    }

    private async Task SendBatchAsync(SmsBatchItem batch)
    {
        if (_isLaunchingSms || batch.PhoneNumbers.Count == 0)
        {
            return;
        }

        _isLaunchingSms = true;
        try
        {
            var smsMessage = new SmsMessage(_session.MessageText, batch.PhoneNumbers.ToArray());
            await Sms.Default.ComposeAsync(smsMessage);

            batch.IsSent = true;
            if (_session.PendingCount > 0)
            {
                SmsBatchQueueStore.Save(_session);
            }
            else
            {
                SmsBatchQueueStore.Clear();
            }

            RefreshUi();
        }
        catch (FeatureNotSupportedException)
        {
            await ShowAlertAsync("Informacja", "Wysyłanie SMS nie jest obsługiwane na tym urządzeniu.");
        }
        catch (Exception ex)
        {
            await ShowAlertAsync("Błąd SMS", $"Nie udało się otworzyć aplikacji SMS: {ex.Message}");
        }
        finally
        {
            _isLaunchingSms = false;
        }
    }

    private async void PrimaryAction_Tapped(object? sender, TappedEventArgs e)
    {
        var nextBatch = _session.Batches.FirstOrDefault(b => !b.IsSent);
        if (nextBatch == null)
        {
            SmsBatchQueueStore.Clear();
            await this.CloseAsync();
            return;
        }

        await SendBatchAsync(nextBatch);
    }

    private async void ClearQueue_Tapped(object? sender, TappedEventArgs e)
    {
        SmsBatchQueueStore.Clear();
        await this.CloseAsync();
    }

    private async void Close_Tapped(object? sender, TappedEventArgs e)
    {
        if (_session.PendingCount > 0)
        {
            SmsBatchQueueStore.Save(_session);
        }
        else
        {
            SmsBatchQueueStore.Clear();
        }

        await this.CloseAsync();
    }

    private static string FormatPhoneCount(int count) => count switch
    {
        1 => "1 numer",
        >= 2 and <= 4 => $"{count} numery",
        _ => $"{count} numerów"
    };

    private static async Task ShowAlertAsync(string title, string message)
    {
        var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page != null)
        {
            await page.DisplayAlertAsync(title, message, "OK");
        }
    }
}
