namespace NgoDonation.Core.Entities;

public class AuditLog
{
    public int LogId { get; set; }
    public string Action { get; set; } = string.Empty;
    public string TableName { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    
    // As per instruction, we should save old/new data. 
    // Although not in the schema, it was listed in requirements. We can add them.
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? IpAddress { get; set; }

    public int? UserId { get; set; }
    public User? User { get; set; }
}
