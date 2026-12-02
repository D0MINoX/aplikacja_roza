using System.Text.Json;

namespace MauiApp1.Services;

/// <summary>
/// Model przechowujący stan postępu odmawiania pełnej części różańca (pięciu tajemnic dziennie) w 31-dniowym cyklu rozważań.
/// Zawiera numer bieżącego dnia oraz słownik zbiorów ukończonych indeksów tajemnic (0–4) dla poszczególnych dni miesiąca.
/// </summary>
internal sealed class RosaryPartProgress
{
    public int Day { get; set; } = RosaryProgressStore.MinDay;
    public Dictionary<int, HashSet<int>> Completed { get; set; } = new();

    /// <summary>
    /// Sprawdza, czy konkretna tajemnica w obrębie wskazanego dnia cyklu została już oznaczona przez użytkownika jako odmówiona.
    /// Wykorzystywana przez widok pełnego różańca do oznaczania ukończonych dziesiątek na liście tajemnic.
    /// </summary>
    /// <param name="day">Numer dnia cyklu (od 5 do 25), dla którego sprawdzany jest stan ukończenia.</param>
    /// <param name="mystery">Zero-bazowy indeks tajemnicy w danej części różańca (od 0 do 4).</param>
    /// <returns><c>true</c>, jeżeli wskazana tajemnica znajduje się w zbiorze ukończonych dla danego dnia; w przeciwnym razie <c>false</c>.</returns>
    public bool IsComplete(int day, int mystery) =>
        Completed.TryGetValue(day, out var mysteries) && mysteries.Contains(mystery);
}

/// <summary>
/// Bezpieczny wątkowo magazyn plikowy JSON zarządzający lokalnym zapisem postępu odmawiania pełnych części różańca w trybie offline.
/// Obsługuje kolejkę rozważań dla dni od 5 do 25 włącznie, chroni dostęp do pliku za pomocą semafora <see cref="SemaphoreSlim"/> oraz wykorzystuje zapis atomowy przez plik tymczasowy <c>.tmp</c>.
/// </summary>
/// <param name="path">Pełna ścieżka docelowego pliku JSON przechowującego postęp wszystkich części różańca na urządzeniu.</param>
internal sealed class RosaryProgressStore(string path)
{
    public const int MinDay = 5;
    public const int MaxDay = 25;

    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>
    /// Odczytuje zawartość pliku JSON z dysku, deserializuje słownik postępu poszczególnych części różańca i przeprowadza rygorystyczną walidację zakresów dni (1–31) oraz tajemnic (0–4).
    /// Jeżeli plik jeszcze nie istnieje, zwraca pusty słownik; w przypadku uszkodzonych danych zgłasza wyjątek <see cref="InvalidDataException"/>.
    /// </summary>
    /// <returns>Słownik mapujący nazwę części różańca na odpowiadający jej obiekt <see cref="RosaryPartProgress"/>.</returns>
    private async Task<Dictionary<string, RosaryPartProgress>> ReadAsync()
    {
        if (!File.Exists(path))
        {
            return new();
        }

        var data = JsonSerializer.Deserialize<Dictionary<string, RosaryPartProgress>>(
            await File.ReadAllTextAsync(path)) ?? throw new InvalidDataException("Nieprawidłowy zapis postępu.");

        if (data.Values.Any(p => p == null || p.Day < 1 || p.Day > 31 || p.Completed == null ||
            p.Completed.Any(d => d.Key < 1 || d.Key > 31 || d.Value == null || d.Value.Any(i => i < 0 || i > 4))))
        {
            throw new InvalidDataException("Nieprawidłowy zapis postępu.");
        }

        return data;
    }

    /// <summary>
    /// Asynchronicznie wczytuje z lokalnego magazynu JSON zapisany postęp dla wybranej części różańca (np. Radosne, Bolesne) pod ochroną semafora.
    /// Gdy dana część nie była jeszcze wcześniej odmawiana, zwraca nową instancję <see cref="RosaryPartProgress"/> ustawioną na pierwszy dzień cyklu.
    /// </summary>
    /// <param name="part">Nazwa części różańca stanowiąca klucz w słowniku postępu.</param>
    /// <returns>Obiekt <see cref="RosaryPartProgress"/> opisujący bieżący dzień i ukończone tajemnice dla wskazanej części.</returns>
    internal async Task<RosaryPartProgress> LoadAsync(string part)
    {
        await Gate.WaitAsync();
        try
        {
            var data = await ReadAsync();
            var progress = data.GetValueOrDefault(part) ?? new RosaryPartProgress();
            progress.Day = Math.Clamp(progress.Day, MinDay, MaxDay);
            while (progress.Day < MaxDay && progress.Completed.TryGetValue(progress.Day, out var done) && done.Count == 5)
            {
                progress.Day++;
            }

            return progress;
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>
    /// Rejestruje odmówienie wskazanej tajemnicy (0–4) w podanym dniu (5–25) dla wybranej części różańca i automatycznie przesuwa wskaźnik bieżącego dnia po ukończeniu kompletu pięciu tajemnic.
    /// Utrwala zaktualizowany stan atomowo poprzez zapis do pliku tymczasowego <c>.tmp</c> i podmianę pliku docelowego, zapobiegając utracie danych przy nagłym zamknięciu aplikacji.
    /// </summary>
    /// <param name="part">Niepusta nazwa części różańca, dla której aktualizowany jest postęp.</param>
    /// <param name="day">Numer dnia cyklu (od 5 do 25), w którym odmówiono tajemnicę.</param>
    /// <param name="mystery">Indeks odmówionej tajemnicy w obrębie części różańca (od 0 do 4).</param>
    /// <returns>Zaktualizowany obiekt <see cref="RosaryPartProgress"/> po zapisaniu zmiany na dysku.</returns>
    internal async Task<RosaryPartProgress> CompleteAsync(string part, int day, int mystery)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(part);
        if (day < MinDay || day > MaxDay || mystery < 0 || mystery > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(day));
        }

        await Gate.WaitAsync();
        try
        {
            var data = await ReadAsync();
            var progress = data.GetValueOrDefault(part) ?? new RosaryPartProgress();
            progress.Day = Math.Clamp(progress.Day, MinDay, MaxDay);
            if (!progress.Completed.TryGetValue(day, out var completed))
            {
                progress.Completed[day] = completed = new();
            }

            completed.Add(mystery);
            while (progress.Day < MaxDay && progress.Completed.TryGetValue(progress.Day, out var done) && done.Count == 5)
            {
                progress.Day++;
            }

            data[part] = progress;
            // Replace only after the complete new document has been written.
            string temporary = path + ".tmp";
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(data));
            File.Move(temporary, path, overwrite: true);
            return progress;
        }
        finally
        {
            Gate.Release();
        }
    }
}
