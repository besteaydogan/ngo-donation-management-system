using NgoDonation.Core.Entities;

namespace NgoDonation.Web.Models;

public class AidListViewModel
{
    public List<AidDistribution> AidDistributions { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? SearchQuery { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
}

public class AidDetailViewModel
{
    public AidDistribution Aid { get; set; } = null!;
}

public class CreateAidViewModel
{
    public int BeneficiaryId { get; set; }
    public string AidType { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public string? Description { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public List<Beneficiary> Beneficiaries { get; set; } = new();
}

public class PendingAidViewModel
{
    public List<AidDistribution> PendingItems { get; set; } = new();
    public int TotalPending { get; set; }
}
