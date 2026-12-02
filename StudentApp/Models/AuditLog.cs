namespace StudentApp.Models;

// Кім, қашан, қандай жазбаны өзгерткенін сақтайтын журнал (бағалар, студенттер, т.б.)
public class AuditLog
{
    public long Id { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public string? UserName { get; set; }
    public string Action { get; set; } = string.Empty;     // Added / Modified / Deleted
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string? Changes { get; set; }                    // JSON: { "Rk1": { "old": 70, "new": 85 } }
}
