using System.Text.Json.Serialization;

namespace MauiApp1.Models
{
    public class RosaryMessage
    {
        public int Id { get; set; }
        public int RosaryId { get; set; }
        public string AuthorName { get; set; }
        public string MessageTitle { get; set; }
        public string MessageBody { get; set; }
        public DateTime CreatedAt { get; set; }

        /// <summary>
        /// Określa po stronie widoku, czy bieżący użytkownik może usunąć to ogłoszenie.
        /// </summary>
        [JsonIgnore]
        public bool CanDelete { get; set; }
    }
}
