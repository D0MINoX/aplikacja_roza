using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;

namespace MauiApp1.Services
{
    /// <summary>
    /// Serwis zarządzający lokalnymi powiadomieniami systemowymi przypominającymi użytkownikowi o codziennej modlitwie różańcowej.
    /// Współpracuje z biblioteką <c>Plugin.LocalNotification</c> oraz ustawieniami zapisanymi w <see cref="Preferences"/>, planując powiadomienia na kolejne siedem dni.
    /// </summary>
    public class NotificationsService
    {
        /// <summary>
        /// Anuluje w systemie operacyjnym wszystkie zaplanowane lokalne przypomnienia o różańcu z puli identyfikatorów od <c>1000</c> do <c>1006</c>.
        /// Wywoływana m.in. po wyłączeniu powiadomień przez użytkownika w ustawieniach aplikacji lub przed przeplanowaniem harmonogramu.
        /// </summary>
        /// <returns>Zadanie asynchroniczne kończące się po wycofaniu wszystkich siedmiu powiadomień z centrum powiadomień urządzenia.</returns>
        public async Task CancelAllReminders()
        {
            for (int i = 0; i < 7; i++)
            {
                LocalNotificationCenter.Current.Cancel(1000 + i);
            }
            await Task.CompletedTask;
        }

        /// <summary>
        /// Sprawdza w natywnym centrum powiadomień systemu operacyjnego, czy aplikacja posiada aktualnie uprawnienia do wyświetlania powiadomień lokalnych.
        /// Pozwala uniknąć prób planowania przypomnień, gdy użytkownik zablokował powiadomienia na poziomie ustawień telefonu.
        /// </summary>
        /// <returns>Zadanie zwracające <c>true</c>, jeżeli powiadomienia lokalne są włączone i dozwolone dla aplikacji; w przeciwnym razie <c>false</c>.</returns>
        public Task<bool> AreRemindersAllowedAsync() => LocalNotificationCenter.Current.AreNotificationsEnabled();

        /// <summary>
        /// Weryfikuje stan uprawnień do powiadomień, a w razie ich braku wyświetla systemowe okno dialogowe z prośbą o przyznanie zgody przez użytkownika.
        /// Po zamknięciu monitu ponownie sprawdza rzeczywisty stan uprawnień w <see cref="LocalNotificationCenter"/>.
        /// </summary>
        /// <returns><c>true</c>, gdy uprawnienia były już nadane lub zostały właśnie zaakceptowane przez użytkownika; w przeciwnym razie <c>false</c>.</returns>
        public async Task<bool> RequestReminderPermissionAsync()
        {
            if (await AreRemindersAllowedAsync())
            {
                return true;
            }

            await LocalNotificationCenter.Current.RequestNotificationPermission();
            return await AreRemindersAllowedAsync();
        }

        /// <summary>
        /// Planuje jednorazowe powiadomienia lokalne o ustalonej godzinie (<c>ReminderTime</c> w <see cref="Preferences"/>, domyślnie 20:00) na najbliższe siedem dni.
        /// Automatycznie pomija terminy z przeszłości oraz anuluje przypomnienie dla dni oznaczonych już jako odmówione pod kluczem <c>Done_yyyy-MM-dd</c>.
        /// </summary>
        /// <returns>Zadanie asynchroniczne reprezentujące proces rejestracji harmonogramu powiadomień w systemie operacyjnym.</returns>
        public async Task ScheduleWeeklyReminders()
        {
            if (!Preferences.Default.Get("RemindersEnabled", false) || !await AreRemindersAllowedAsync())
            {
                return;
            }

            string savedTime = Preferences.Default.Get("ReminderTime", "20:00:00");
            if (!TimeSpan.TryParse(savedTime, out TimeSpan targetTime))
            {
                targetTime = new TimeSpan(20, 0, 0);
            }

            for (int i = 0; i < 7; i++)
            {
                DateTime notifyDate = DateTime.Today.AddDays(i).Add(targetTime);

                if (notifyDate < DateTime.Now)
                {
                    continue;
                }

                string dayKey = notifyDate.ToString("yyyy-MM-dd");
                if (Preferences.Default.Get($"Done_{dayKey}", false))
                {
                    LocalNotificationCenter.Current.Cancel(1000 + i);
                    continue;
                }

                var request = new NotificationRequest
                {
                    NotificationId = 1000 + i,
                    Title = "Czas na Różaniec 📿",
                    Description = "Chwila wytchnienia z Maryją. Twoje dzisiejsze rozważanie już na Ciebie czeka.",
                    Schedule = new NotificationRequestSchedule
                    {
                        NotifyTime = notifyDate,
                        RepeatType = NotificationRepeat.No
                    }
                };

                await LocalNotificationCenter.Current.Show(request);
            }
        }
    }
}
