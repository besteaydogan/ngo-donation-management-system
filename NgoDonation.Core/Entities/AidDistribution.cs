namespace NgoDonation.Core.Entities;

public class AidDistribution
{
    public int AidId { get; set; }
    public string AidType { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public bool IsApproved { get; set; }
    public DateTime Date { get; set; }

    public int BeneficiaryId { get; set; }
    public Beneficiary Beneficiary { get; set; } = null!;

    public int UserId { get; set; }
    public User User { get; set; } = null!;
}
