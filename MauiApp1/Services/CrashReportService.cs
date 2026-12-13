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
        private const string CrashPrefix = "[CRASH]";
        private const string ErrorPrefix = "[ERROR]";
        private static readonly object FileLock = new();
        private static int _handlersRegistered;
        private static int _fatalCrashSavedInProcess;
        private static int _promptInProgress;
        private static int _promptHandledInSession;
        private static string? _cachedCrashFilePath;
        private static string? _cachedAppLine;
        private static string? _cachedDeviceLine;

#if ANDROID
        private static JavaUncaughtExceptionHandler? _javaExceptionHandler;
#endif

        /// <summary>
        /// Podpina globalne zdarzenia nieobsłużonych wyjątków .NET oraz specyficznych dla platformy, aby zapisać szczegóły awarii przed zamknięciem procesu.
        /// Wielokrotne wywołanie jest bezpieczne i nie duplikuje subskrypcji.
        /// </summary>
        public static void RegisterGlobalHandlers()
        {
            InitializeCachedInfo();

            if (Interlocked.Exchange(ref _handlersRegistered, 1) == 1)
            {
                return;
            }

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                SaveCrash("AppDomain.UnhandledException", e.ExceptionObject as Exception, e.ExceptionObject?.ToString(), isFatalCrash: true);
            };

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                SaveCrash("TaskScheduler.UnobservedTaskException", e.Exception, isFatalCrash: false);
                e.SetObserved();
            };

#if ANDROID
            Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) =>
            {
                SaveCrash("AndroidEnvironment.UnhandledException", e.Exception, isFatalCrash: true);
            };

            try
            {
                var previousHandler = Java.Lang.Thread.DefaultUncaughtExceptionHandler;
                if (previousHandler is not JavaUncaughtExceptionHandler)
                {
                    _javaExceptionHandler = new JavaUncaughtExceptionHandler(previousHandler);
                    Java.Lang.Thread.DefaultUncaughtExceptionHandler = _javaExceptionHandler;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CrashReportService Java handler registration error: {ex.Message}");
            }
#endif

#if IOS || MACCATALYST
            ObjCRuntime.Runtime.MarshalManagedException += (_, e) =>
            {
                SaveCrash("ObjCRuntime.MarshalManagedException", e.Exception, isFatalCrash: true);
            };

            ObjCRuntime.Runtime.MarshalObjectiveCException += (_, e) =>
            {
                SaveCrash("ObjCRuntime.MarshalObjectiveCException", null, e.Exception?.ToString(), isFatalCrash: true);
            };
#endif
        }

        /// <summary>
        /// Zapisuje anonimowy raport techniczny wyjątku (czas UTC, wersja aplikacji, platforma/model urządzenia oraz stack trace) w pliku lokalnym.
        /// Metoda nigdy nie rzuca wyjątków.
        /// </summary>
        public static void SaveCrash(string source, Exception? exception, string? fallbackDetails = null, bool isFatalCrash = false)
        {
            try
            {
                if (isFatalCrash && Interlocked.CompareExchange(ref _fatalCrashSavedInProcess, 1, 0) == 1)
                {
                    return;
                }

                string path = GetCrashFilePath();
                string prefix = isFatalCrash ? CrashPrefix : ErrorPrefix;

                var sb = new StringBuilder();
                sb.AppendLine($"{prefix} {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC | {source}");

                string? appLine = _cachedAppLine ?? TryBuildAppLine();
                if (!string.IsNullOrEmpty(appLine))
                {
                    sb.AppendLine(appLine);
                }

                string? deviceLine = _cachedDeviceLine ?? TryBuildDeviceLine();
                if (!string.IsNullOrEmpty(deviceLine))
                {
                    sb.AppendLine(deviceLine);
                }

                string details = exception != null
                    ? exception.ToString()
                    : (fallbackDetails ?? "Brak szczegółów wyjątku.");
                sb.Append(details);

                string content = sb.ToString();

                bool lockAcquired = false;
                try
                {
                    lockAcquired = Monitor.TryEnter(FileLock, TimeSpan.FromMilliseconds(500));
                    if (!lockAcquired && !isFatalCrash)
                    {
                        return;
                    }

                    if (!isFatalCrash && ExistingFileIsFatalCrash(path))
                    {
                        return;
                    }

                    string? directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    string tempPath = path + ".tmp";
                    byte[] bytes = Encoding.UTF8.GetBytes(content);
                    using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        fs.Write(bytes, 0, bytes.Length);
                        fs.Flush(flushToDisk: true);
                    }

                    File.Move(tempPath, path, overwrite: true);
                }
                finally
                {
                    if (lockAcquired)
                    {
                        Monitor.Exit(FileLock);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CrashReportService.SaveCrash error: {ex.Message}");
            }
        }

        /// <summary>
        /// Sprawdza, czy istnieje zapisany raport z poprzedniej awarii i po bezpiecznym podpięciu widoku pyta użytkownika o zgodę na wysyłkę.
        /// Wysyła raport do API wyłącznie po wyraźnym potwierdzeniu; w przypadku odmowy usuwa plik lokalny.
        /// </summary>
        public static async Task PromptAndSendPendingCrashAsync(Page page, ErrorService errorService)
        {
            if (Volatile.Read(ref _promptHandledInSession) == 1)
            {
                return;
            }

            if (Interlocked.CompareExchange(ref _promptInProgress, 1, 0) != 0)
            {
                return;
            }

            try
            {
                string? reportText = ReadCrashFile();
                if (string.IsNullOrWhiteSpace(reportText))
                {
                    Interlocked.Exchange(ref _promptHandledInSession, 1);
                    return;
                }

                await Task.Delay(350);

                if (page.Handler == null || page.Window == null)
                {
                    return;
                }

                bool isErrorOnly = reportText.StartsWith(ErrorPrefix, StringComparison.Ordinal);
                string title = isErrorOnly
                    ? "Wykryto wcześniejszy błąd aplikacji"
                    : "Wykryto wcześniejsze zamknięcie aplikacji";
                string promptMessage = isErrorOnly
                    ? "Podczas poprzedniego uruchomienia wystąpił nieoczekiwany błąd techniczny. Czy chcesz wysłać anonimowy raport techniczny (treść błędu, model urządzenia i wersję systemu), aby pomóc nam to naprawić?"
                    : "Podczas poprzedniego uruchomienia aplikacja została nieoczekiwanie zamknięta. Czy chcesz wysłać anonimowy raport techniczny (treść błędu, model urządzenia i wersję systemu), aby pomóc nam to naprawić?";

                bool confirmed = await MainThread.InvokeOnMainThreadAsync(() =>
                    page.DisplayAlertAsync(title, promptMessage, "Wyślij raport", "Nie wysyłaj"));

                Interlocked.Exchange(ref _promptHandledInSession, 1);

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
                    await MainThread.InvokeOnMainThreadAsync(() =>
                        page.DisplayAlertAsync("Dziękujemy", "Raport techniczny został wysłany.", "OK"));
                }
                else
                {
                    string failureDetail = string.IsNullOrWhiteSpace(result.ErrorMessage)
                        ? "Brak połączenia z serwerem."
                        : result.ErrorMessage.Trim();
                    if (failureDetail.Length > 200)
                    {
                        failureDetail = failureDetail.Substring(0, 197) + "...";
                    }

                    await MainThread.InvokeOnMainThreadAsync(() =>
                        page.DisplayAlertAsync(
                            "Nie udało się wysłać",
                            $"{failureDetail} Zapytamy ponownie przy kolejnym uruchomieniu aplikacji.",
                            "OK"));
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"CrashReportService.PromptAndSendPendingCrashAsync error: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _promptInProgress, 0);
            }
        }

        private static string InitializeCachedInfo()
        {
            if (string.IsNullOrEmpty(_cachedCrashFilePath))
            {
                string dir;
                try
                {
                    dir = FileSystem.AppDataDirectory;
                }
                catch
                {
                    dir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                }

                if (string.IsNullOrWhiteSpace(dir))
                {
                    dir = AppContext.BaseDirectory;
                }

                try
                {
                    Directory.CreateDirectory(dir);
                }
                catch
                {
                }

                _cachedCrashFilePath = Path.Combine(dir, "last_crash.txt");
            }

            _cachedAppLine ??= TryBuildAppLine();
            _cachedDeviceLine ??= TryBuildDeviceLine();

            return _cachedCrashFilePath;
        }

        private static string GetCrashFilePath()
        {
            return _cachedCrashFilePath ?? InitializeCachedInfo();
        }

        private static string? TryBuildAppLine()
        {
            try
            {
                return $"App: {AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";
            }
            catch
            {
                return null;
            }
        }

        private static string? TryBuildDeviceLine()
        {
            try
            {
                return $"Device: {DeviceInfo.Current.Platform} {DeviceInfo.Current.VersionString} | {DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}";
            }
            catch
            {
                return null;
            }
        }

        private static bool ExistingFileIsFatalCrash(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return false;
                }

                using var reader = new StreamReader(path, Encoding.UTF8);
                string? firstLine = reader.ReadLine();
                return firstLine != null && firstLine.StartsWith(CrashPrefix, StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        private static string? ReadCrashFile()
        {
            try
            {
                string path = GetCrashFilePath();
                lock (FileLock)
                {
                    if (!File.Exists(path))
                    {
                        return null;
                    }

                    return File.ReadAllText(path, Encoding.UTF8);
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
                string path = GetCrashFilePath();
                lock (FileLock)
                {
                    if (File.Exists(path))
                    {
                        File.Delete(path);
                    }
                }
            }
            catch
            {
            }
        }

#if ANDROID
        private sealed class JavaUncaughtExceptionHandler : Java.Lang.Object, Java.Lang.Thread.IUncaughtExceptionHandler
        {
            private readonly Java.Lang.Thread.IUncaughtExceptionHandler? _previousHandler;

            public JavaUncaughtExceptionHandler(Java.Lang.Thread.IUncaughtExceptionHandler? previousHandler)
            {
                _previousHandler = previousHandler;
            }

            public void UncaughtException(Java.Lang.Thread t, Java.Lang.Throwable e)
            {
                SaveCrash("Android.Java.UncaughtException", e, e?.ToString(), isFatalCrash: true);
                _previousHandler?.UncaughtException(t, e);
            }
        }
#endif
    }
}
