using System.Text.Json.Serialization;

namespace MauiApp1.Models
{
    /// <summary>
    /// Wiadomość czatu zelatorów głównych i administratorów zwracana przez <c>api/LeaderChat</c>
    /// oraz właściwości pomocnicze do renderowania dymków czatu w stylu komunikatora.
    /// </summary>
    public class LeaderChatMessage
    {
        public int Id { get; set; }
        public int AuthorUserId { get; set; }
        public string AuthorName { get; set; } = string.Empty;
        public int AuthorRole { get; set; }
        public string? ParishName { get; set; }
        public string MessageBody { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }

        [JsonIgnore]
        public bool IsMine { get; set; }

        [JsonIgnore]
        public bool IsOther => !IsMine;

        [JsonIgnore]
        public bool CanDelete { get; set; }

        [JsonIgnore]
        public bool ShowDateHeader { get; set; }

        [JsonIgnore]
        public string DateHeaderText { get; set; } = string.Empty;

        [JsonIgnore]
        public bool ShowAuthorHeader { get; set; }

        [JsonIgnore]
        public string AuthorHeaderText
        {
            get
            {
                string name = string.IsNullOrWhiteSpace(AuthorName) ? "Użytkownik" : AuthorName.Trim();
                if (AuthorRole == 0)
                {
                    return $"{name} • Administrator";
                }

                if (!string.IsNullOrWhiteSpace(ParishName))
                {
                    return $"{name} • {ParishName.Trim()}";
                }

                return $"{name} • Zelator główny";
            }
        }

        [JsonIgnore]
        public string TimeText => CreatedAt.ToString("HH:mm");

        [JsonIgnore]
        public Color BubbleBackgroundColor { get; set; } = Colors.Gray;

        [JsonIgnore]
        public Color BubbleTextColor { get; set; } = Colors.White;

        [JsonIgnore]
        public Color BubbleTimeColor { get; set; } = Colors.LightGray;
    }
}
