using System.Diagnostics;
using System.Text.Json;

namespace MauiApp1.Services;

/// <summary>
/// Pojedyncza paczka SMS odpowiadająca jednej róży różańcowej (lub jej fragmentowi, jeśli przekracza limit 20 numerów).
/// </summary>
public sealed class SmsBatchItem
{
    public int RosaryId { get; set; }
    public string RosaryName { get; set; } = string.Empty;
    public List<string> PhoneNumbers { get; set; } = new();
    public bool IsSent { get; set; }
}

/// <summary>
/// Zapisana lokalnie sesja wielopaczkowej wysyłki SMS (treść wiadomości oraz lista paczek po różach).
/// </summary>
public sealed class SmsBatchSession
{
    public string MessageText { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public List<SmsBatchItem> Batches { get; set; } = new();

    public int SentCount => Batches.Count(b => b.IsSent);
    public int PendingCount => Batches.Count(b => !b.IsSent);
    public int TotalRecipients => Batches.Sum(b => b.PhoneNumbers.Count);
}

/// <summary>
/// Trwały lokalny magazyn kolejki paczek SMS w pliku JSON w katalogu danych aplikacji.
/// Chroni przed utratą postępu wysyłki, jeśli użytkownik przerwie pracę lub system zamknie aplikację w tle.
/// </summary>
public static class SmsBatchQueueStore
{
    private const int DefaultMaxPhonesPerBatch = 20;

    private static string StorePath => Path.Combine(FileSystem.AppDataDirectory, "sms-batch-queue.json");

    /// <summary>
    /// Buduje listę paczek SMS pogrupowanych po różach z globalną deduplikacją numerów (ta sama osoba w dwóch różach otrzyma SMS tylko raz).
    /// Jeśli w pojedynczej róży znajdzie się więcej niż <paramref name="maxPhonesPerBatch"/> numerów, dzieli ją na pod-paczki.
    /// </summary>
    public static SmsBatchSession BuildSession(
        string messageText,
        IEnumerable<(int RosaryId, string RosaryName, IEnumerable<string> Phones)> perRosaryPhones,
        int maxPhonesPerBatch = DefaultMaxPhonesPerBatch)
    {
        var session = new SmsBatchSession
        {
            MessageText = messageText ?? string.Empty,
            CreatedAtUtc = DateTime.UtcNow
        };

        var seenNormalized = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (rosaryId, rosaryName, phones) in perRosaryPhones)
        {
            var uniqueForRosary = new List<string>();
            if (phones != null)
            {
                foreach (var rawPhone in phones)
                {
                    if (string.IsNullOrWhiteSpace(rawPhone))
                    {
                        continue;
                    }

                    string trimmed = rawPhone.Trim();
                    string normalized = NormalizePhoneKey(trimmed);
                    if (string.IsNullOrEmpty(normalized) || !seenNormalized.Add(normalized))
                    {
                        continue;
                    }

                    uniqueForRosary.Add(trimmed);
                }
            }

            if (uniqueForRosary.Count == 0)
            {
                continue;
            }

            string displayName = string.IsNullOrWhiteSpace(rosaryName) ? "Róża różańcowa" : rosaryName.Trim();

            if (uniqueForRosary.Count <= maxPhonesPerBatch)
            {
                session.Batches.Add(new SmsBatchItem
                {
                    RosaryId = rosaryId,
                    RosaryName = displayName,
                    PhoneNumbers = uniqueForRosary,
                    IsSent = false
                });
            }
            else
            {
                int totalChunks = (int)Math.Ceiling(uniqueForRosary.Count / (double)maxPhonesPerBatch);
                for (int i = 0; i < totalChunks; i++)
                {
                    var slice = uniqueForRosary
                        .Skip(i * maxPhonesPerBatch)
                        .Take(maxPhonesPerBatch)
                        .ToList();

                    session.Batches.Add(new SmsBatchItem
                    {
                        RosaryId = rosaryId,
                        RosaryName = $"{displayName} ({i + 1}/{totalChunks})",
                        PhoneNumbers = slice,
                        IsSent = false
                    });
                }
            }
        }

        return session;
    }

    public static void Save(SmsBatchSession session)
    {
        try
        {
            string? dir = Path.GetDirectoryName(StorePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            string json = JsonSerializer.Serialize(session);
            File.WriteAllText(StorePath, json);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SmsBatchQueueStore.Save error: {ex.Message}");
        }
    }

    public static SmsBatchSession? Load()
    {
        try
        {
            if (!File.Exists(StorePath))
            {
                return null;
            }

            string json = File.ReadAllText(StorePath);
            var session = JsonSerializer.Deserialize<SmsBatchSession>(json);
            if (session == null || session.Batches.Count == 0)
            {
                return null;
            }

            return session;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SmsBatchQueueStore.Load error: {ex.Message}");
            return null;
        }
    }

    public static void Clear()
    {
        try
        {
            if (File.Exists(StorePath))
            {
                File.Delete(StorePath);
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"SmsBatchQueueStore.Clear error: {ex.Message}");
        }
    }

    private static string NormalizePhoneKey(string phone)
    {
        Span<char> buf = stackalloc char[phone.Length];
        int len = 0;
        foreach (char c in phone)
        {
            if (char.IsDigit(c) || (c == '+' && len == 0))
            {
                buf[len++] = c;
            }
        }

        return new string(buf[..len]);
    }
}
