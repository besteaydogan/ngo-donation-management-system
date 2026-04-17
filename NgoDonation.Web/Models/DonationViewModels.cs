using NgoDonation.Core.Entities;

namespace NgoDonation.Web.Models;

public class DonationListViewModel
{
    public List<Donation> Donations { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? SearchQuery { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
}

public class DonationDetailViewModel
{
    public Donation Donation { get; set; } = null!;
}

public class CreateDonationViewModel
{
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public int DonorId { get; set; }
    public List<Donor> Donors { get; set; } = new();
    public IFormFile? Receipt { get; set; }
    public string Currency { get; set; } = "TRY";
    public List<string> Currencies { get; set; } = new() { "TRY", "USD", "EUR", "GBP" };
}

public class EditDonationViewModel
{
    public int DonationId { get; set; }
    public int DonorId { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; }
    public IFormFile? Receipt { get; set; }
    public string Currency { get; set; } = "TRY";
    public List<string> Currencies { get; set; } = new() { "TRY", "USD", "EUR", "GBP" };
    public List<NgoDonation.Core.Entities.Donor> Donors { get; set; } = new List<NgoDonation.Core.Entities.Donor>();
}
