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
    private const string HasPreviousStateKey = "HasPreviousRosaryCycleState";
    private const string PreviousMysteryKey = "PreviousCompletedCalendarMystery";
    private const string PreviousCompleteDateKey = "PreviousLastCompleteDate";
    private const string PreviousRestoreKey = "PreviousRestoreCalendarOnStart";
    private const string PreviousResetDateKey = "PreviousRosaryCycleResetDate";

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
    /// Sprawdza bez modyfikowania preferencji, czy istnieje aktywna, niewygasła tajemnica do przywrócenia na starcie aplikacji.
    /// </summary>
    /// <param name="today">Aktualna data porównywana z zaplanowanym terminem resetu cyklu.</param>
    /// <returns><c>true</c>, jeżeli zapisaną tajemnicę można przywrócić bez wywołania resetu; w przeciwnym razie <c>false</c>.</returns>
    internal static bool HasRestorableMystery(DateTime today)
    {
        if (string.IsNullOrEmpty(SavedMystery) || !Preferences.Default.Get(RestoreKey, true))
        {
            return false;
        }

        long scheduled = Preferences.Default.Get(ResetDateKey, 0L);
        return scheduled == 0 || today.Date.Ticks < scheduled;
    }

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
        ClearPreviousState();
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

        bool canRestore = CanRestore(today);
        string previousMystery = canRestore ? SavedMystery : string.Empty;
        int previousDay = canRestore ? Preferences.Default.Get("LastCompleteDate", -1) : -1;
        long previousResetDate = canRestore ? Preferences.Default.Get(ResetDateKey, 0L) : 0L;

        // Zapamiętaj poprzedni stan przed nadpisaniem, aby odkliknięcie "Ukończono" mogło go przywrócić.
        Preferences.Default.Set(HasPreviousStateKey, true);
        Preferences.Default.Set(PreviousMysteryKey, previousMystery);
        Preferences.Default.Set(PreviousCompleteDateKey, previousDay);
        Preferences.Default.Set(PreviousRestoreKey, canRestore && previousDay >= 0 && !string.IsNullOrEmpty(previousMystery));
        if (previousResetDate > 0)
        {
            Preferences.Default.Set(PreviousResetDateKey, previousResetDate);
        }
        else
        {
            Preferences.Default.Remove(PreviousResetDateKey);
        }

        if (!canRestore || !string.Equals(SavedMystery, mystery, StringComparison.OrdinalIgnoreCase))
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

    /// <summary>
    /// Cofa oznaczenie rozważania jako ukończonego dla wskazanej tajemnicy i dnia.
    /// Jeśli odklikany jest ostatnio zapisany dzień i istnieje zapamiętany poprzedni stan cyklu, przywraca go w całości (dzień, tajemnicę oraz ewentualną datę resetu);
    /// w przeciwnym razie cofa postęp o jeden dzień wstecz (<c>day - 1</c>) lub czyści postęp po odkliknięciu dnia 0.
    /// </summary>
    /// <param name="mystery">Pełna nazwa tajemnicy różańcowej.</param>
    /// <param name="day">Numer dnia, dla którego użytkownik odkliknął przycisk <c>Ukończono</c> (0–31).</param>
    /// <param name="today">Aktualna data wykorzystywana do sprawdzenia ważności cyklu.</param>
    internal static void Uncomplete(string mystery, int day, DateTime today)
    {
        if (string.IsNullOrWhiteSpace(mystery) || day < 0 || day > 31)
        {
            return;
        }

        ExpireIfDue(today);

        int currentCompleted = CompletedDay(mystery);
        if (currentCompleted < 0 || day > currentCompleted)
        {
            return;
        }

        if (day == currentCompleted && Preferences.Default.Get(HasPreviousStateKey, false))
        {
            string prevMystery = Preferences.Default.Get(PreviousMysteryKey, string.Empty);
            int prevDay = Preferences.Default.Get(PreviousCompleteDateKey, -1);
            bool prevRestore = Preferences.Default.Get(PreviousRestoreKey, false);
            long prevResetDate = Preferences.Default.Get(PreviousResetDateKey, 0L);

            ClearPreviousState();

            if (prevRestore && !string.IsNullOrEmpty(prevMystery) && prevDay >= 0 &&
                (!string.Equals(prevMystery, mystery, StringComparison.OrdinalIgnoreCase) || prevDay < day))
            {
                Preferences.Default.Set(MysteryKey, prevMystery);
                Preferences.Default.Set("LastCompleteDate", prevDay);
                Preferences.Default.Set(RestoreKey, true);

                if (prevResetDate > 0)
                {
                    Preferences.Default.Set(ResetDateKey, prevResetDate);
                }
                else
                {
                    Preferences.Default.Remove(ResetDateKey);
                }

                return;
            }

            Preferences.Default.Set(MysteryKey, string.Empty);
            Preferences.Default.Set("LastCompleteDate", -1);
            Preferences.Default.Set(RestoreKey, false);
            Preferences.Default.Remove(ResetDateKey);
            return;
        }

        ClearPreviousState();

        int fallbackDay = day - 1;
        if (fallbackDay >= 0)
        {
            Preferences.Default.Set(MysteryKey, mystery);
            Preferences.Default.Set("LastCompleteDate", fallbackDay);
            Preferences.Default.Set(RestoreKey, true);

            if (fallbackDay < 28)
            {
                Preferences.Default.Remove(ResetDateKey);
            }
        }
        else
        {
            Preferences.Default.Set(MysteryKey, string.Empty);
            Preferences.Default.Set("LastCompleteDate", -1);
            Preferences.Default.Set(RestoreKey, false);
            Preferences.Default.Remove(ResetDateKey);
        }
    }

    private static void ClearPreviousState()
    {
        Preferences.Default.Remove(HasPreviousStateKey);
        Preferences.Default.Remove(PreviousMysteryKey);
        Preferences.Default.Remove(PreviousCompleteDateKey);
        Preferences.Default.Remove(PreviousRestoreKey);
        Preferences.Default.Remove(PreviousResetDateKey);
    }
}
