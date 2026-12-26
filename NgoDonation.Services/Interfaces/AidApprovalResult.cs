using NgoDonation.Core.Entities;

namespace NgoDonation.Services.Interfaces;

public enum AidApprovalStatus
{
    Approved,
    NotFound,
    AlreadyApproved,
    StockNotFound,
    InsufficientStock,
    Conflict
}

public sealed record AidApprovalResult(
    AidApprovalStatus Status,
    AidDistribution? Aid = null,
    int? AvailableStock = null,
    bool ExpenseRecorded = false);
