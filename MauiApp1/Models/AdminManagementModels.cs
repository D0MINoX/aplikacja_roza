namespace MauiApp1.Models
{
    /// <summary>
    /// Model szczegółowych danych róży różańcowej prezentowany w panelu zarządzania pojedynczą różą.
    /// </summary>
    public class AdminRosaryDetails
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int ParishId { get; set; }
        public string ParishName { get; set; } = string.Empty;
        public int? ZelatorId { get; set; }
        public string ZelatorName { get; set; } = string.Empty;
        public int MemberCount { get; set; }
    }

    /// <summary>
    /// Model szczegółowych danych parafii prezentowany na liście zarządzania parafiami w panelu administratora.
    /// </summary>
    public class AdminParishDetails
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? City { get; set; }
        public int RosariesCount { get; set; }
        public int? MainZelatorId { get; set; }
        public string MainZelatorName { get; set; } = string.Empty;
    }
}
