namespace NgoDonation.Core.Entities;

public class Donation
{
    public int DonationId { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; }
    public string? ReceiptPath { get; set; }

    public int DonorId { get; set; }
    public Donor Donor { get; set; } = null!;

    public int UserId { get; set; }
    public User User { get; set; } = null!;
}
