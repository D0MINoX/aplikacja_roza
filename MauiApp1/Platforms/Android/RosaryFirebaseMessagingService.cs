using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Firebase.Messaging;
using MauiApp1.Services;
using System.Diagnostics;

namespace MauiApp1.Platforms.Android;

/// <summary>
/// Usługa Firebase Cloud Messaging odbierająca na Androidzie odświeżenia tokenu FCM
/// oraz przychodzące powiadomienia push o nowych wiadomościach w róży, gdy aplikacja jest na pierwszym planie.
/// </summary>
[Service(Exported = false)]
[IntentFilter(new[] { "com.google.firebase.MESSAGING_EVENT" })]
public class RosaryFirebaseMessagingService : FirebaseMessagingService
{
    private const string CachedTokenKey = "FcmDeviceToken";

#pragma warning disable CS0672
    public override void OnNewToken(string token)
#pragma warning restore CS0672
    {
        base.OnNewToken(token);

        if (string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        string trimmed = token.Trim();
        Preferences.Default.Set(CachedTokenKey, trimmed);

        var pushService = IPlatformApplication.Current?.Services.GetService<PushNotificationService>();
        if (pushService != null)
        {
            _ = pushService.OnTokenRefreshedAsync(trimmed);
        }
    }

    public override void OnMessageReceived(RemoteMessage message)
    {
        base.OnMessageReceived(message);

        try
        {
            if (OperatingSystem.IsAndroidVersionAtLeast(33) &&
                ContextCompat.CheckSelfPermission(this, Manifest.Permission.PostNotifications) != Permission.Granted)
            {
                return;
            }

            EnsureChannel();

            var notification = message.GetNotification();
            message.Data.TryGetValue("type", out string? notificationType);
            message.Data.TryGetValue("title", out string? dataTitle);
            message.Data.TryGetValue("body", out string? dataBody);
            message.Data.TryGetValue("rosaryId", out string? rosaryIdStr);

            bool isLeaderChat = string.Equals(notificationType, "leader_chat", StringComparison.OrdinalIgnoreCase);

            // Gdy użytkownik ma już otwarty ekran czatu zelatorów na pierwszym planie, nie dubluj powiadomienia banerem
            if (isLeaderChat && Shell.Current?.CurrentPage is Views.LeaderChatPage)
            {
                return;
            }

            string title = !string.IsNullOrWhiteSpace(notification?.Title)
                ? notification!.Title!
                : (!string.IsNullOrWhiteSpace(dataTitle) ? dataTitle : (isLeaderChat ? "Czat zelatorów" : "Nowa wiadomość"));

            string body = !string.IsNullOrWhiteSpace(notification?.Body)
                ? notification!.Body!
                : (!string.IsNullOrWhiteSpace(dataBody) ? dataBody : "Otwórz aplikację, aby przeczytać wiadomość.");

            var intent = new Intent(this, typeof(MainActivity));
            intent.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
            if (!string.IsNullOrWhiteSpace(notificationType))
            {
                intent.PutExtra("type", notificationType);
            }
            if (!string.IsNullOrWhiteSpace(rosaryIdStr))
            {
                intent.PutExtra("rosaryId", rosaryIdStr);
            }

            int notificationId;
            if (isLeaderChat)
            {
                notificationId = 60000;
            }
            else
            {
                notificationId = int.TryParse(rosaryIdStr, out int parsedId) && parsedId > 0
                    ? 50000 + parsedId
                    : (int)(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() % int.MaxValue);
            }

            var pendingFlags = PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable;
            var pendingIntent = PendingIntent.GetActivity(this, notificationId, intent, pendingFlags);

            var builder = new NotificationCompat.Builder(this, MainActivity.RosaryMessagesChannelId)
                .SetSmallIcon(Resource.Mipmap.appicon)
                .SetContentTitle(title)
                .SetContentText(body)
                .SetStyle(new NotificationCompat.BigTextStyle().BigText(body))
                .SetWhen(Java.Lang.JavaSystem.CurrentTimeMillis())
                .SetShowWhen(true)
                .SetAutoCancel(true)
                .SetPriority((int)NotificationPriority.High)
                .SetDefaults((int)NotificationDefaults.All)
                .SetContentIntent(pendingIntent);

            NotificationManagerCompat.From(this).Notify(notificationId, builder.Build());
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"RosaryFirebaseMessagingService.OnMessageReceived error: {ex.Message}");
        }
    }

    private void EnsureChannel()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            return;
        }

        if (GetSystemService(NotificationService) is NotificationManager manager &&
            manager.GetNotificationChannel(MainActivity.RosaryMessagesChannelId) == null)
        {
            var channel = new NotificationChannel(
                MainActivity.RosaryMessagesChannelId,
                "Wiadomości róży",
                NotificationImportance.High)
            {
                Description = "Powiadomienia o nowych ogłoszeniach w Twojej róży różańcowej"
            };
            manager.CreateNotificationChannel(channel);
        }
    }
}
