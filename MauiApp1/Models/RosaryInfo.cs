namespace MauiApp1.Models
{
    /// <summary>
    /// Model informacji o róży różańcowej zwracany przez API na potrzeby list róż, profilu użytkownika oraz ekranu dołączania do grupy.
    /// Zawiera podstawowe dane identyfikacyjne oraz opcjonalne informacje o zapełnieniu i statusie zgłoszenia bieżącego użytkownika.
    /// </summary>
    public class RosaryInfo
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int MemberCount { get; set; }
        public bool IsFull { get; set; }
        public bool IsPending { get; set; }
        public bool IsMember { get; set; }
        public int? ParishId { get; set; }
        public string? ParishName { get; set; }
        public string? ParishCity { get; set; }
    }
}
