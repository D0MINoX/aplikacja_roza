using CommunityToolkit.Maui;
using MauiApp1.Controls;
using MauiApp1.Services;
using MauiApp1.Views;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using Plugin.LocalNotification;
using Plugin.Maui.Audio;

#if ANDROID
using System.Runtime.CompilerServices;
using Android.Content.Res;
using Android.Views;
#endif

namespace MauiApp1
{
    /// <summary>
    /// Statyczna klasa konfiguracyjna stanowiąca punkt wejścia budowania aplikacji wieloplatformowej .NET MAUI.
    /// Odpowiada za inicjalizację bibliotek zewnętrznych, dostosowanie natywnych handlerów kontrolek na platformie Android oraz rejestrację serwisów i widoków w kontenerze DI.
    /// </summary>
    public static class MauiProgram
    {
        /// <summary>
        /// Tworzy, konfiguruje i buduje główny obiekt <see cref="MauiApp"/> wraz z obsługą CommunityToolkit, powiadomień lokalnych oraz odtwarzacza audio MP3.
        /// Konfiguruje klienta <see cref="HttpClient"/> wskazującego na serwer API różańca, mapuje niestandardowy kolor podkreślenia kontrolek formularzy na Androidzie oraz rejestruje wszystkie serwisy i strony w kontenerze zależności.
        /// </summary>
        /// <returns>W pełni skonfigurowana i gotowa do uruchomienia instancja aplikacji <see cref="MauiApp"/>.</returns>
        public static MauiApp CreateMauiApp()
        {
            CrashReportService.RegisterGlobalHandlers();

            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMauiCommunityToolkit()
                .UseLocalNotification()
                .AddAudio()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

            //string baseAddress = "https://rosary.zse-2.krakow.pl";
            string baseAddress = "https://api.rosaryapi.pl";
            //#if DEBUG
            //            var handler = new HttpClientHandler();
            //            handler.ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true;
            //
            //            // Wybierz odpowiedni adres lokalny
            //            string baseAddress = DeviceInfo.DeviceType == DeviceType.Virtual
            //                                 ? "https://10.0.2.2:7206/"
            //                                 : "https://localhost:7206/";
            //
            //            builder.Services.AddSingleton(new HttpClient(handler) { BaseAddress = new Uri(baseAddress) });
            //#endif

            // Zmiana underline color dla MyEntry
            EntryHandler.Mapper.AppendToMapping(nameof(MyEntry.UnderlineColor), (handler, view) =>
            {
#if ANDROID
                if (view is MyEntry myEntry)
                {
                    handler.PlatformView.BackgroundTintList =
                        ColorStateList.ValueOf(myEntry.UnderlineColor.ToPlatform());
                }
#endif
            });

            // Zmiana underline color dla MyEditor oraz umożliwienie wewnętrznego przewijania na Androidzie
            EditorHandler.Mapper.AppendToMapping(nameof(MyEditor.UnderlineColor), (handler, view) =>
            {
#if ANDROID
                if (view is MyEditor myEditor)
                {
                    handler.PlatformView.BackgroundTintList =
                        ColorStateList.ValueOf(myEditor.UnderlineColor.ToPlatform());
                    AttachAndroidEditorInnerScroll(handler.PlatformView);
                }
#endif
            });

            // Zmiana underline color dla MyTimePicker
            TimePickerHandler.Mapper.AppendToMapping(nameof(MyTimePicker.UnderlineColor), (handler, view) =>
            {
#if ANDROID
                if (view is MyTimePicker myTimePicker)
                {
                    handler.PlatformView.BackgroundTintList =
                        ColorStateList.ValueOf(myTimePicker.UnderlineColor.ToPlatform());
                }
#endif
            });

            var tokenStore = new AuthTokenStore();
            builder.Services.AddSingleton(tokenStore);

            var authHandler = new AuthHeaderHandler(tokenStore)
            {
                InnerHandler = new HttpClientHandler()
            };

            builder.Services.AddSingleton(new HttpClient(authHandler)
            {
                BaseAddress = new Uri(baseAddress),
                Timeout = TimeSpan.FromSeconds(25)
            });

#if DEBUG
            builder.Logging.AddDebug();
#endif

#if ANDROID
            builder.Services.AddSingleton<IPushTokenProvider, MauiApp1.Platforms.Android.AndroidPushTokenProvider>();
#else
            builder.Services.AddSingleton<IPushTokenProvider, NullPushTokenProvider>();
#endif
            builder.Services.AddSingleton<PushNotificationService>();
            builder.Services.AddSingleton<AuthService>();
            builder.Services.AddSingleton<ParishService>();
            builder.Services.AddSingleton<MessagesService>();
            builder.Services.AddSingleton<LeaderChatService>();
            builder.Services.AddSingleton<MeditationsService>();
            builder.Services.AddSingleton<MeditationAudioService>();
            builder.Services.AddSingleton<RosaryService>();
            builder.Services.AddSingleton<AdminService>();
            builder.Services.AddSingleton<NotificationsService>();
            builder.Services.AddSingleton<ErrorService>();

            builder.Services.AddTransient<MainPage>();
            builder.Services.AddTransient<FullMeditationPage>();
            builder.Services.AddTransient<FullRosaryPage>();
            builder.Services.AddTransient<SettingsPage>();
            builder.Services.AddTransient<UserGuidePage>();
            builder.Services.AddTransient<AboutPage>();
            builder.Services.AddTransient<MyRosaryPage>();
            builder.Services.AddTransient<LoginPage>();
            builder.Services.AddTransient<LoginRequiredPage>();
            builder.Services.AddTransient<ProfilePage>();
            builder.Services.AddTransient<SelectParish>();
            builder.Services.AddTransient<JoinRosaryPage>();
            builder.Services.AddTransient<RegisterPage>();
            builder.Services.AddTransient<AdminPage>();
            builder.Services.AddTransient<RosaryMenagementPage>();
            builder.Services.AddTransient<UserVerificationPage>();
            builder.Services.AddTransient<AdminRosariesPage>();
            builder.Services.AddTransient<RosaryAddPage>();
            builder.Services.AddTransient<MeditationAddPage>();
            builder.Services.AddTransient<MeditationAudioUploadPage>();
            builder.Services.AddTransient<ChangeUserPrivilagiesPage>();
            builder.Services.AddTransient<MessagesPage>();
            builder.Services.AddTransient<LeaderChatPage>();
            builder.Services.AddTransient<MyRosariesListPage>();
            builder.Services.AddTransient<ParishAddPage>();
            builder.Services.AddTransient<ParishIntentionsPage>();
            builder.Services.AddTransient<ExternalNumbersMenagementPage>();
            builder.Services.AddTransient<AgreementsMenagementPage>();
            builder.Services.AddTransient<ExternalNumbersPage>();
            builder.Services.AddTransient<ErrorManagementPage>();
            builder.Services.AddTransient<ReportBugPage>();

            return builder.Build();
        }

#if ANDROID
        private static readonly ConditionalWeakTable<Android.Views.View, object> _editorScrollAttached = new();

        private static void AttachAndroidEditorInnerScroll(Android.Views.View platformView)
        {
            platformView.VerticalScrollBarEnabled = true;

            if (_editorScrollAttached.TryGetValue(platformView, out _))
            {
                return;
            }

            _editorScrollAttached.Add(platformView, new object());
            platformView.Touch += (sender, e) =>
            {
                if (sender is Android.Views.View v && e.Event != null)
                {
                    if (v.CanScrollVertically(-1) || v.CanScrollVertically(1))
                    {
                        v.Parent?.RequestDisallowInterceptTouchEvent(true);
                    }

                    if (e.Event.ActionMasked == MotionEventActions.Up || e.Event.ActionMasked == MotionEventActions.Cancel)
                    {
                        v.Parent?.RequestDisallowInterceptTouchEvent(false);
                    }
                }

                e.Handled = false;
            };
        }
#endif
    }
}
