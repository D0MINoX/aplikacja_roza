using Android;
using Android.Content.PM;
using Android.Gms.Tasks;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using Firebase;
using Firebase.Messaging;
using MauiApp1.Services;
using System.Diagnostics;

namespace MauiApp1.Platforms.Android;

/// <summary>
/// Natywny dostawca tokenu Firebase Cloud Messaging (FCM) dla systemu Android.
/// Jednorazowo prosi zalogowanego użytkownika o uprawnienie <c>POST_NOTIFICATIONS</c> (Android 13+)
/// i asynchronicznie pobiera bieżący token rejestracyjny urządzenia z <see cref="FirebaseMessaging"/>.
/// </summary>
public sealed class AndroidPushTokenProvider : IPushTokenProvider
{
    private const string PermissionPromptedKey = "AndroidPushPermissionPrompted";
    private const int NotificationPermissionRequestCode = 9101;

    public async Task<string?> GetTokenAsync()
    {
        try
        {
            RequestNotificationPermissionIfNeeded();

            var context = global::Android.App.Application.Context;
            if (FirebaseApp.GetApps(context).Count == 0)
            {
                if (FirebaseApp.InitializeApp(context) == null)
                {
                    Debug.WriteLine("AndroidPushTokenProvider: FirebaseApp nie zostało zainicjalizowane (sprawdź google-services.json).");
                    return null;
                }
            }

            var tcs = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            FirebaseMessaging.Instance.GetToken().AddOnCompleteListener(new TokenCompleteListener(tcs));

            var completed = await System.Threading.Tasks.Task.WhenAny(tcs.Task, System.Threading.Tasks.Task.Delay(TimeSpan.FromSeconds(10)));
            return completed == tcs.Task ? await tcs.Task : null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"AndroidPushTokenProvider.GetTokenAsync error: {ex.Message}");
            return null;
        }
    }

    private static void RequestNotificationPermissionIfNeeded()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            return;
        }

        if (Preferences.Default.Get(PermissionPromptedKey, false))
        {
            return;
        }

        var activity = Platform.CurrentActivity;
        if (activity == null)
        {
            return;
        }

        if (ContextCompat.CheckSelfPermission(activity, Manifest.Permission.PostNotifications) == Permission.Granted)
        {
            Preferences.Default.Set(PermissionPromptedKey, true);
            return;
        }

        Preferences.Default.Set(PermissionPromptedKey, true);
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                ActivityCompat.RequestPermissions(
                    activity,
                    new[] { Manifest.Permission.PostNotifications },
                    NotificationPermissionRequestCode);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"RequestNotificationPermission error: {ex.Message}");
            }
        });
    }

    private sealed class TokenCompleteListener : Java.Lang.Object, IOnCompleteListener
    {
        private readonly TaskCompletionSource<string?> _tcs;

        public TokenCompleteListener(TaskCompletionSource<string?> tcs)
        {
            _tcs = tcs;
        }

        public void OnComplete(global::Android.Gms.Tasks.Task task)
        {
            if (task.IsSuccessful && task.Result != null)
            {
                _tcs.TrySetResult(task.Result.ToString());
            }
            else
            {
                Debug.WriteLine($"FCM GetToken failed: {task.Exception?.Message}");
                _tcs.TrySetResult(null);
            }
        }
    }
}
