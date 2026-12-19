using CommunityToolkit.Maui.Views;
using System.Net;
using System.Text;

namespace MauiApp1.Components;

/// <summary>
/// Zamykalny popup wyświetlający intencje papieskie (dla każdego użytkownika)
/// oraz opcjonalnie intencje parafialne (dla użytkowników należących do parafii).
/// </summary>
public partial class ParishIntentionsPopup : Popup
{
    private static readonly string[] MonthNames =
    {
        "Styczeń", "Luty", "Marzec", "Kwiecień", "Maj", "Czerwiec",
        "Lipiec", "Sierpień", "Wrzesień", "Październik", "Listopad", "Grudzień"
    };

    public ParishIntentionsPopup(string papalHtml, bool showParishIntentions, string parishName, string parishHtml, int month = 0)
    {
        InitializeComponent();
        ApplyResponsiveSize();

        if (month is >= 1 and <= 12)
        {
            TitleLabel.Text = $"Intencje – {MonthNames[month - 1]}";
        }

        var body = new StringBuilder();

        string normalizedPapal = NormalizeHtml(papalHtml);
        body.Append("<section class='intention-section'>");
        body.Append("<h2 class='section-title'>Intencje papieskie</h2>");
        if (string.IsNullOrWhiteSpace(normalizedPapal))
        {
            body.Append("<p class='empty-note'>Brak wpisanych intencji papieskich.</p>");
        }
        else
        {
            body.Append(normalizedPapal);
        }
        body.Append("</section>");

        if (showParishIntentions)
        {
            string normalizedParish = NormalizeHtml(parishHtml);
            string safeParishName = WebUtility.HtmlEncode(parishName ?? string.Empty);

            body.Append("<hr class='section-divider'/>");
            body.Append("<section class='intention-section'>");
            body.Append("<h2 class='section-title'>Intencje parafialne</h2>");
            if (!string.IsNullOrWhiteSpace(safeParishName))
            {
                body.Append($"<div class='parish-subtitle'>{safeParishName}</div>");
            }

            if (string.IsNullOrWhiteSpace(normalizedParish))
            {
                body.Append("<p class='empty-note'>Brak wpisanych intencji parafialnych.</p>");
            }
            else
            {
                body.Append(normalizedParish);
            }
            body.Append("</section>");
        }

        LoadHtml(body.ToString());
    }

    private void ApplyResponsiveSize()
    {
        var window = Application.Current?.Windows.FirstOrDefault();
        double availWidth = window?.Width > 0
            ? window.Width
            : DeviceDisplay.Current.MainDisplayInfo.Width / Math.Max(1.0, DeviceDisplay.Current.MainDisplayInfo.Density);
        double availHeight = window?.Height > 0
            ? window.Height
            : DeviceDisplay.Current.MainDisplayInfo.Height / Math.Max(1.0, DeviceDisplay.Current.MainDisplayInfo.Density);

        bool isDesktop = DeviceInfo.Current.Idiom == DeviceIdiom.Desktop || DeviceInfo.Current.Platform == DevicePlatform.WinUI;
        double popupWidth = isDesktop
            ? Math.Clamp(availWidth * 0.72, 460, 720)
            : Math.Clamp(availWidth - 32, 300, 520);
        double webHeight = isDesktop
            ? Math.Clamp(availHeight * 0.62, 380, 560)
            : Math.Clamp(availHeight * 0.56, 320, 480);

        RootBorder.WidthRequest = popupWidth;
        WebViewBorder.HeightRequest = webHeight;
    }

    private static string NormalizeHtml(string? html)
    {
        string trimmed = html?.Trim() ?? string.Empty;
        return trimmed == "<p><br></p>" ? string.Empty : trimmed;
    }

    private void LoadHtml(string contentHtml)
    {
        bool isDark = Preferences.Get("app_main_theme", false);
        string bgColor = isDark ? "#080808" : "#FAFAFA";
        string textColor = isDark ? "#F1F1F1" : "#1F1F1F";
        string mutedColor = isDark ? "#B0B0B0" : "#666666";
        string dividerColor = isDark ? "#333333" : "#E0D6B8";

        string fullHtml = $@"
<!DOCTYPE html>
<html lang='pl'>
<head>
    <meta charset='utf-8'>
    <meta http-equiv='Content-Security-Policy' content=""default-src 'none'; script-src 'none'; object-src 'none'; frame-src 'none'; connect-src 'none'; base-uri 'none'; form-action 'none'; style-src 'unsafe-inline'; img-src data:;"">
    <meta name='viewport' content='width=device-width, initial-scale=1.0, maximum-scale=1.0, user-scalable=no'>
    <style>
        body {{
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif;
            font-size: 16px;
            line-height: 1.55;
            color: {textColor};
            background-color: {bgColor};
            padding: 8px;
            margin: 0;
            word-wrap: break-word;
        }}
        p {{ margin-top: 0; margin-bottom: 10px; }}
        h1, h2, h3 {{ color: {textColor}; margin-top: 8px; margin-bottom: 6px; }}
        .section-title {{
            font-size: 18px;
            font-weight: 700;
            margin-top: 2px;
            margin-bottom: 6px;
        }}
        .parish-subtitle {{
            font-size: 13px;
            color: {mutedColor};
            margin-bottom: 10px;
        }}
        .empty-note {{
            font-style: italic;
            color: {mutedColor};
            margin-bottom: 8px;
        }}
        .section-divider {{
            border: 0;
            border-top: 1px solid {dividerColor};
            margin: 16px 0;
        }}
        .ql-align-center {{ text-align: center; }}
        .ql-align-right {{ text-align: right; }}
        .ql-align-justify {{ text-align: justify; }}
    </style>
</head>
<body>
    {contentHtml}
</body>
</html>";

        IntentionsWebView.Source = new HtmlWebViewSource { Html = fullHtml };
    }

    private void OnWebViewNavigating(object? sender, WebNavigatingEventArgs e)
    {
        if (Uri.TryCreate(e.Url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && uri.Host != "0.0.0.1"
            && uri.Host != "0.0.0.0"
            && uri.Host != "localhost")
        {
            e.Cancel = true;
        }
    }

    private async void Close_Tapped(object? sender, TappedEventArgs e)
    {
        await this.CloseAsync();
    }
}
