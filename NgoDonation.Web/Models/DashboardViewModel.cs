namespace NgoDonation.Web.Models;

public class DashboardViewModel
{
    public decimal TotalCash { get; set; }
    public int BeneficiariesReachedThisMonth { get; set; }
    public int ActiveDonors { get; set; }
    public int PendingAidRequests { get; set; }
    public List<ActivityModel> RecentActivities { get; set; } = new List<ActivityModel>();
}

public class ActivityModel
{
    public string User { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string Table { get; set; } = string.Empty;
    public DateTime Date { get; set; }
}
