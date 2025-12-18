namespace MK.Pharmacy.Models
{
    public class AuditLog
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public string? UserName { get; set; }
        public string? UserRole { get; set; }
        public string Action { get; set; } = null!;
        public int? RecordId { get; set; }
        public string Domain { get; set; } = null!;
        public string? Details { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;

        public User User { get; set; } = null!;

    }
}
