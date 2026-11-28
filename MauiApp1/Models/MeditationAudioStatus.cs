namespace MauiApp1.Models
{
    /// <summary>
    /// Reprezentuje status pojedynczego pliku nagrania MP3 (dla konkretnego dnia 0–31) na serwerze API.
    /// </summary>
    public class MeditationAudioDayStatus
    {
        public int Day { get; set; }
        public string FileName { get; set; } = string.Empty;
        public bool Exists { get; set; }
        public long SizeBytes { get; set; }
        public DateTime? LastModifiedUtc { get; set; }
    }

    /// <summary>
    /// Zbiorczy raport obecności nagrań audio MP3 dla wszystkich 32 dni wskazanej tajemnicy różańcowej na serwerze.
    /// </summary>
    public class MeditationAudioMysteryStatus
    {
        public string Title { get; set; } = string.Empty;
        public string FolderName { get; set; } = string.Empty;
        public int UploadedCount { get; set; }
        public int TotalCount { get; set; } = 32;
        public List<MeditationAudioDayStatus> Days { get; set; } = new();
    }
}
