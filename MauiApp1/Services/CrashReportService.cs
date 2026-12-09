using MauiApp1.Models;
using System.Diagnostics;
using System.Text;

namespace MauiApp1.Services
{
    /// <summary>
    /// Rejestruje globalne przechwytywacze nieobsłużonych wyjątków i zapisuje ostatni raport techniczny błędu lokalnie na urządzeniu.
    /// Przy kolejnym uruchomieniu aplikacji pyta użytkownika o wyraźną zgodę przed wysłaniem raportu na endpoint <c>api/Error/submit</c>.
    /// </summary>
    public static class CrashReportService
    {
        private const int MaxReportLength = 3800;
        private static readonly object FileLock = new();
        private static int _handlersRegistered;
        private static int _promptCheckedInSession;

        private static string CrashFilePath => Path.Combine(FileSystem.AppDataDirectory, "last_crash.txt");

        /// <summary>
        /// Podpina globalne zdarzenia nieobsłużonych wyjątków .NET (oraz Androida), aby zapisać szczegóły awarii przed zamknięciem procesu.
        /// Wielokrotne wywołanie jest bezpieczne i nie duplikuje subskrypcji.
        /// </summary>
        public static void RegisterGlobalHandlers()
        {
            if (Interlocked.Exchange(ref _handlersRegistered, 1) == 1)
            {
                return;
            }

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                SaveCrash("AppDomain.UnhandledException", e.ExceptionObject as Exception, e.ExceptionObject?.ToString());
            };

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                SaveCrash("TaskScheduler.UnobservedTaskException", e.Exception);
                e.SetObserved();
            };

#if ANDROID
            Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) =>
            {
                SaveCrash("AndroidEnvironment.UnhandledException", e.Exception);
            };
#endif
        }

        /// <summary>
        /// Zapisuje anonimowy raport techniczny wyjątku (czas UTC, wersja aplikacji, platforma/model urządzenia oraz stack trace) w pliku lokalnym.
        /// Metoda nigdy nie rzuca wyjątków.
        /// </summary>
        public static void SaveCrash(string source, Exception? exception, string? fallbackDetails = null)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine($"[CRASH] {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC | {source}");

                try
                {
                    sb.AppendLine($"App: {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})");
                }
                catch
                {
                }

                try
                {
                    sb.AppendLine($"Device: {DeviceInfo.Current.Platform} {DeviceInfo.Current.VersionString} | {DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}");
                }
                catch
                {
                }

                string details = exception != null
                    ? exception.ToString()
                    : (fallbackDetails ?? "Brak szczegółów wyjątku.");
                sb.Append(details);

                string content = sb.ToString();
                if (content.Length > MaxReportLength)
                {
                    content = content.Substring(0, MaxReportLength - 20) + "\n...[obcięto]";
                }

                lock (FileLock)
                {
                    File.WriteAllText(CrashFilePath, content, Encoding.UTF8);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CrashReportService.SaveCrash error: {ex.Message}");
            }
        }

        /// <summary>
        /// Sprawdza raz na uruchomienie aplikacji, czy istnieje zapisany raport z poprzedniej awarii.
        /// Wysyła go do API wyłącznie po wyraźnym potwierdzeniu przez użytkownika; w przypadku odmowy usuwa plik lokalny.
        /// </summary>
        public static async Task PromptAndSendPendingCrashAsync(Page page, ErrorService errorService)
        {
            if (Interlocked.Exchange(ref _promptCheckedInSession, 1) == 1)
            {
                return;
            }

            string? reportText = ReadCrashFile();
            if (string.IsNullOrWhiteSpace(reportText))
            {
                return;
            }

            try
            {
                bool confirmed = await page.DisplayAlertAsync(
                    "Wykryto wcześniejsze zamknięcie aplikacji",
                    "Podczas poprzedniego uruchomienia aplikacja została nieoczekiwanie zamknięta. Czy chcesz wysłać anonimowy raport techniczny (treść błędu, model urządzenia i wersję systemu), aby pomóc nam to naprawić?",
                    "Wyślij raport",
                    "Nie wysyłaj");

                if (!confirmed)
                {
                    DeleteCrashFile();
                    return;
                }

                var result = await errorService.SubmitErrorAsync(new ErrorReport
                {
                    ErrorMessage = reportText,
                    UserPhone = null
                });

                if (result.isSuccess)
                {
                    DeleteCrashFile();
                    await page.DisplayAlertAsync("Dziękujemy", "Raport techniczny został wysłany.", "OK");
                }
                else
                {
                    await page.DisplayAlertAsync(
                        "Nie udało się wysłać",
                        "Brak połączenia z serwerem. Zapytamy ponownie przy kolejnym uruchomieniu aplikacji.",
                        "OK");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CrashReportService.PromptAndSendPendingCrashAsync error: {ex.Message}");
            }
        }

        private static string? ReadCrashFile()
        {
            try
            {
                lock (FileLock)
                {
                    if (!File.Exists(CrashFilePath))
                    {
                        return null;
                    }

                    return File.ReadAllText(CrashFilePath, Encoding.UTF8);
                }
            }
            catch
            {
                return null;
            }
        }

        private static void DeleteCrashFile()
        {
            try
            {
                lock (FileLock)
                {
                    if (File.Exists(CrashFilePath))
                    {
                        File.Delete(CrashFilePath);
                    }
                }
            }
            catch
            {
            }
        }
    }
}
