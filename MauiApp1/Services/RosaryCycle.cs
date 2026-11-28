namespace MauiApp1.Services;

/// <summary>
/// Statyczna klasa pomocnicza zarządzająca stanem 30-dniowego (miesięcznego) cyklu rozważań różańcowych w lokalnych preferencjach urządzenia (<see cref="Preferences"/>).
/// Odpowiada za pamiętanie ostatnio odmawianej tajemnicy i ukończonego dnia, migrację starszych kluczy konfiguracji oraz automatyczne wygaszanie cyklu w najbliższą niedzielę po osiągnięciu końcówki miesiąca.
/// </summary>
internal static class RosaryCycle
{
    private const string RestoreKey = "RestoreCalendarOnStart";
    private const string ResetDateKey = "RosaryCycleResetDate";
    private const string MysteryKey = "CompletedCalendarMystery";

    /// <summary>
    /// Pobiera nazwę tajemnicy różańcowej powiązanej z aktywnym, ukończonym dniem w kalendarzu rozważań.
    /// Przy pierwszym odczycie przeprowadza jednorazową migrację ze starszych kluczy preferencji (<c>LastMystery</c> i <c>LastCompleteDate</c>), jeżeli użytkownik miał wcześniej ukończony dzień.
    /// </summary>
    internal static string SavedMystery
    {
        get
        {
            // Migrate only a legacy choice with an explicitly completed day.
            if (!Preferences.Default.ContainsKey(MysteryKey))
            {
                Preferences.Default.Set(
                    MysteryKey,
                    Preferences.Default.Get("LastCompleteDate", -1) >= 0
                        ? Preferences.Default.Get("LastMystery", string.Empty)
                        : string.Empty);
            }

            return Preferences.Default.Get(MysteryKey, string.Empty);
        }
    }

    /// <summary>
    /// Sprawdza, czy podczas uruchamiania widoku rozważań należy automatycznie przywrócić zapisany postęp kalendarza z bieżącego cyklu miesięcznego.
    /// Uwzględnia obecność zapisanej tajemnicy, flagę <c>RestoreCalendarOnStart</c> oraz weryfikuje, czy nie minął już zaplanowany termin niedzielnego resetu.
    /// </summary>
    /// <param name="today">Aktualna data wykorzystywana do sprawdzenia ewentualnego wygaśnięcia cyklu.</param>
    /// <returns><c>true</c>, jeżeli zapisany postęp tajemnicy jest nadal ważny i może zostać przywrócony; w przeciwnym razie <c>false</c>.</returns>
    internal static bool CanRestore(DateTime today) =>
        !string.IsNullOrEmpty(SavedMystery) &&
        Preferences.Default.Get(RestoreKey, true) &&
        !ExpireIfDue(today);

    /// <summary>
    /// Sprawdza, czy bieżąca data osiągnęła lub przekroczyła zaplanowany w <see cref="Preferences"/> dzień resetu cyklu różańcowego (<c>RosaryCycleResetDate</c>).
    /// Jeśli termin nadszedł, wyłącza flagę przywracania kalendarza i usuwa klucz daty resetu, przygotowując aplikację na rozpoczęcie nowej tajemnicy w nowym miesiącu.
    /// </summary>
    /// <param name="today">Bieżąca data kalendarzowa porównywana z zapisaną liczbą taktów zegara (<c>Ticks</c>) daty resetu.</param>
    /// <returns><c>true</c>, gdy zaplanowany termin resetu minął i cykl został właśnie wygaszony; <c>false</c>, gdy cykl pozostaje aktywny.</returns>
    internal static bool ExpireIfDue(DateTime today)
    {
        long scheduled = Preferences.Default.Get(ResetDateKey, 0L);
        if (scheduled == 0 || today.Date.Ticks < scheduled)
        {
            return false;
        }

        Preferences.Default.Set(RestoreKey, false);
        Preferences.Default.Remove(ResetDateKey);
        return true;
    }

    /// <summary>
    /// Ustawia w preferencjach wybraną przez użytkownika do przeglądania tajemnicę różańcową (<c>LastMystery</c>) po uprzednim upewnieniu się, że migracja starszych danych została zakończona.
    /// Jeżeli wybrana tajemnica pokrywa się z aktywnie odmawianą tajemnicą cyklu, przywraca jej ostatnio ukończony dzień; w przeciwnym razie ustawia dzień pierwszy.
    /// </summary>
    /// <param name="mystery">Pełna nazwa wybranej tajemnicy różańcowej.</param>
    /// <param name="today">Aktualna data przekazywana w kontekście operacji wyboru tajemnicy.</param>
    internal static void SelectMystery(string mystery, DateTime today)
    {
        _ = SavedMystery; // Finish legacy migration before changing the browsing selection.
        Preferences.Default.Set("LastMystery", mystery);
        int completedDay = CompletedDay(mystery);
        Preferences.Default.Set("LastDate", completedDay >= 0 ? completedDay : 1);
    }

    /// <summary>
    /// Pobiera numer ostatnio ukończonego dnia rozważania dla wskazanej tajemnicy różańcowej, o ile przywracanie cyklu jest aktywne.
    /// Zwraca wartość ujemną, gdy użytkownik przegląda inną tajemnicę niż ta, w której zapisano postęp miesięczny.
    /// </summary>
    /// <param name="mystery">Nazwa tajemnicy różańcowej porównywana bez uwzględniania wielkości liter z zapisaną tajemnicą cyklu.</param>
    /// <returns>Numer ostatnio ukończonego dnia (od 0 do 31) lub <c>-1</c>, jeśli dla tej tajemnicy nie ma aktywnego postępu.</returns>
    internal static int CompletedDay(string mystery) =>
        Preferences.Default.Get(RestoreKey, true) &&
        string.Equals(SavedMystery, mystery, StringComparison.OrdinalIgnoreCase)
            ? Preferences.Default.Get("LastCompleteDate", -1)
            : -1;

    /// <summary>
    /// Zapisuje w <see cref="Preferences"/> pod kluczem <c>LastDate</c> aktualnie wybrany przez użytkownika dzień rozważania na ekranie kalendarza.
    /// Pozwala zachować ostatnio przeglądany dzień bez oznaczania go jeszcze jako ukończonego modlitewnie.
    /// </summary>
    /// <param name="day">Numer wybranego dnia w cyklu rozważań.</param>
    /// <param name="today">Bieżąca data przekazywana przy zmianie wybranego dnia.</param>
    internal static void SelectDay(int day, DateTime today) =>
        Preferences.Default.Set("LastDate", day);

    /// <summary>
    /// Rejestruje ukończenie rozważania dla podanej tajemnicy oraz dnia cyklu w <see cref="Preferences"/> i aktywuje przywracanie kalendarza przy kolejnym starcie.
    /// Po ukończeniu 28. lub późniejszego dnia cyklu wylicza datę najbliższej niedzieli (zmiany tajemnic różańcowych) i planuje automatyczny reset kalendarza.
    /// </summary>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej, której dzień został odmówiony.</param>
    /// <param name="day">Numer ukończonego dnia cyklu miesięcznego (z przedziału od 0 do 31).</param>
    /// <param name="today">Aktualna data służąca do weryfikacji ważności cyklu oraz wyliczenia terminu najbliższej niedzieli.</param>
    internal static void Complete(string mystery, int day, DateTime today)
    {
        if (string.IsNullOrWhiteSpace(mystery) || day < 0 || day > 31)
        {
            return;
        }

        if (!CanRestore(today) || !string.Equals(SavedMystery, mystery, StringComparison.OrdinalIgnoreCase))
        {
            Preferences.Default.Remove(ResetDateKey);
        }

        Preferences.Default.Set(MysteryKey, mystery);
        Preferences.Default.Set("LastMystery", mystery);
        Preferences.Default.Set("LastCompleteDate", day);
        Preferences.Default.Set("LastDate", day);
        Preferences.Default.Set(RestoreKey, true);

        if (day >= 28 && !Preferences.Default.ContainsKey(ResetDateKey))
        {
            int daysUntilSunday = (7 - (int)today.DayOfWeek) % 7;
            Preferences.Default.Set(ResetDateKey, today.Date.AddDays(daysUntilSunday).Ticks);
        }
    }
}
