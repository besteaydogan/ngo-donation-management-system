namespace NgoDonation.Core.Entities;

public enum TransactionType
{
    Income,
    Expense
}

public class FinancialLedger
{
    public int Id { get; set; }
    public TransactionType TransactionType { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public string Description { get; set; } = string.Empty;

    public int? UserId { get; set; }
    public User? User { get; set; }
}
