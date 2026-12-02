namespace MauiApp1.Models
{
    /// <summary>
    /// Model reprezentujący wpis w rejestrze zgód RODO / regulaminowych oraz kontaktowych 
    /// .
    /// Udostępnia pomocnicze właściwości sformatowane na potrzeby czytelnej prezentacji na listach administracyjnych.
    /// </summary>
    public class UserConsent
    {
        public int Id { get; set; }
        public int? UserId { get; set; }
        public int? ExternalMemberId { get; set; }
        public string ConsentType { get; set; } = string.Empty;
        public string DocumentVersion { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string IpAddress { get; set; } = string.Empty;

        /// <summary>
        /// Czytelny opis podmiotu, którego dotyczy zgoda (użytkownik aplikacji lub zewnętrzny uczestnik SMS).
        /// </summary>
        public string SubjectDisplay =>
            UserId.HasValue
                ? $"Użytkownik #{UserId.Value}"
                : ExternalMemberId.HasValue
                    ? $"Zewnętrzny #{ExternalMemberId.Value}"
                    : "Nieprzypisany";

        /// <summary>
        /// Przyjazna polska nazwa rodzaju udzielonej zgody mapowana z identyfikatora technicznego w bazie.
        /// </summary>
        public string ConsentTypeDisplay => ConsentType?.ToLowerInvariant() switch
        {
            "terms_and_privacy" => "Regulamin i polityka prywatności",
            "sms_contact_consent" => "Zgoda na kontakt SMS",
            "privacy_policy" => "Polityka prywatności",
            "terms" or "terms_of_service" or "regulamin" => "Regulamin",
            _ => string.IsNullOrWhiteSpace(ConsentType) ? "Brak typu" : ConsentType
        };

        /// <summary>
        /// Czytelna polska etykieta statusu zgody.
        /// </summary>
        public string StatusDisplay => Status?.ToLowerInvariant() switch
        {
            "accepted" => "Zaakceptowana",
            "revoked" or "withdrawn" => "Wycofana",
            _ => string.IsNullOrWhiteSpace(Status) ? "—" : Status
        };

        /// <summary>
        /// Sformatowana lokalna data i godzina udzielenia zgody.
        /// </summary>
        public string CreatedAtDisplay => CreatedAt == default
            ? "—"
            : CreatedAt.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
    }
}
