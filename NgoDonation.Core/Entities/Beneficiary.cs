namespace NgoDonation.Core.Entities;

public class Beneficiary
{
    public int BeneficiaryId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;

    public ICollection<AidDistribution> AidDistributions { get; set; } = new List<AidDistribution>();
}
