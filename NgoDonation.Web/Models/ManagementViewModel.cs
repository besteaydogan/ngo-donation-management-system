using NgoDonation.Core.Entities;

namespace NgoDonation.Web.Models;

public class ManagementViewModel
{
    public List<User> Users { get; set; } = new();
    public List<SystemSetting> Settings { get; set; } = new();
    public List<ActivityModel> AuditLogs { get; set; } = new();
}
