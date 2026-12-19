using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using MauiApp1.Services;

namespace MauiApp1
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, WindowSoftInputMode = SoftInput.AdjustResize, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        public const string RosaryMessagesChannelId = "rosary_messages";

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            EnsureRosaryMessagesNotificationChannel();
            HandleNotificationIntent(Intent);
        }

        protected override void OnNewIntent(Intent? intent)
        {
            base.OnNewIntent(intent);
            HandleNotificationIntent(intent);
        }

        private void EnsureRosaryMessagesNotificationChannel()
        {
            if (!OperatingSystem.IsAndroidVersionAtLeast(26))
            {
                return;
            }

            if (GetSystemService(NotificationService) is NotificationManager manager &&
                manager.GetNotificationChannel(RosaryMessagesChannelId) == null)
            {
                var channel = new NotificationChannel(
                    RosaryMessagesChannelId,
                    "Wiadomości róży",
                    NotificationImportance.High)
                {
                    Description = "Powiadomienia o nowych ogłoszeniach w Twojej róży różańcowej"
                };
                manager.CreateNotificationChannel(channel);
            }
        }

        private static void HandleNotificationIntent(Intent? intent)
        {
            if (intent?.Extras == null)
            {
                return;
            }

            string? notificationType = intent.Extras.GetString("type");
            if (string.Equals(notificationType, "leader_chat", StringComparison.OrdinalIgnoreCase))
            {
                intent.RemoveExtra("type");
                var pushService = IPlatformApplication.Current?.Services.GetService<PushNotificationService>();
                if (pushService != null)
                {
                    _ = pushService.HandleLeaderChatNotificationTapAsync();
                }

                return;
            }

            string? rawRosaryId = intent.Extras.GetString("rosaryId");
            if (int.TryParse(rawRosaryId, out int rosaryId) && rosaryId > 0)
            {
                intent.RemoveExtra("rosaryId");
                var pushService = IPlatformApplication.Current?.Services.GetService<PushNotificationService>();
                if (pushService != null)
                {
                    _ = pushService.HandleRosaryMessageNotificationTapAsync(rosaryId);
                }
            }
        }
    }
}
