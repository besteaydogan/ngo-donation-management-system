namespace NgoDonation.Core.Entities;

public class User
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;

    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;

    public ICollection<Donation> Donations { get; set; } = new List<Donation>();
    public ICollection<AidDistribution> AidDistributions { get; set; } = new List<AidDistribution>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
