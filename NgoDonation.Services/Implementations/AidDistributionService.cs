using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Interfaces;

namespace NgoDonation.Services.Implementations;

public class AidDistributionService : IAidDistributionService
{
    private readonly AppDbContext _context;

    public AidDistributionService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<AidDistribution>> GetAllAsync()
    {
        return await _context.AidDistributions
            .Include(a => a.Beneficiary)
            .Include(a => a.User)
            .ToListAsync();
    }

    public async Task<AidDistribution?> GetByIdAsync(int aidId)
    {
        return await _context.AidDistributions
            .Include(a => a.Beneficiary)
            .Include(a => a.User)
            .FirstOrDefaultAsync(a => a.AidId == aidId);
    }

    public async Task<bool> RequestAidAsync(int beneficiaryId, string aidType, int quantity, int volunteerId)
    {
        // 1. Check current stock
        var item = await _context.Inventory.FirstOrDefaultAsync(i => i.ItemName.ToLower() == aidType.ToLower());
        if (item == null || item.CurrentStock < quantity)
        {
            return false; // Insufficient stock
        }

        // 2. Check approval threshold from SystemSettings
        var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.KeyName == "ApprovalThresholdLimit");
        int threshold = 1000;
        if (setting != null && int.TryParse(setting.KeyValue, out int parsedLimit))
        {
            threshold = parsedLimit;
        }

        bool requiresApproval = false;
        if (aidType.ToLower() == "cash")
        {
            if (quantity >= threshold)
                requiresApproval = true;
        }
        else
        {
            // For items, the requirement says "assistance of 1,000 TL or more (or bulk food supplies) is recorded... PendingApproval"
            // Let's assume quantity >= threshold means bulk
            // We use simple condition: if quantity >= 50 or it is bulk, require approval
            if (quantity >= 50)
                requiresApproval = true;
        }

        var distribution = new AidDistribution
        {
            AidType = aidType,
            Quantity = quantity,
            Date = DateTime.UtcNow,
            BeneficiaryId = beneficiaryId,
            UserId = volunteerId,
            IsApproved = !requiresApproval // If it doesn't require approval, it's instantly approved
        };

        if (distribution.IsApproved)
        {
            item.CurrentStock -= quantity;
        }

        await _context.AidDistributions.AddAsync(distribution);
        await _context.SaveChangesAsync();

        return true;
    }

    public async Task<bool> ApproveAidAsync(int aidId, int adminId) =>
        (await ApproveWithDetailsAsync(aidId, adminId)).Status == AidApprovalStatus.Approved;

    public async Task<AidApprovalResult> ApproveWithDetailsAsync(int aidId, int approverId)
    {
        var aid = await _context.AidDistributions
            .Include(a => a.Beneficiary)
            .FirstOrDefaultAsync(a => a.AidId == aidId);
        if (aid == null)
            return new(AidApprovalStatus.NotFound);
        if (aid.IsApproved)
            return new(AidApprovalStatus.AlreadyApproved, aid);

        var aidType = aid.AidType.ToLowerInvariant();
        var item = await _context.Inventory
            .Where(i => i.ItemName.ToLower() == aidType || (aidType == "cash aid" && i.ItemName.ToLower() == "cash"))
            .OrderByDescending(i => i.ItemName == aid.AidType)
            .ThenBy(i => i.ItemId)
            .FirstOrDefaultAsync();
        if (item == null)
            return new(AidApprovalStatus.StockNotFound, aid);
        if (item.CurrentStock < aid.Quantity)
            return new(AidApprovalStatus.InsufficientStock, aid, item.CurrentStock);

        item.CurrentStock -= aid.Quantity;
        aid.IsApproved = true;

        FinancialLedger? expense = null;
        if (string.Equals(item.ItemName, "cash", StringComparison.OrdinalIgnoreCase))
        {
            expense = new FinancialLedger
            {
                TransactionType = TransactionType.Expense,
                Amount = aid.Quantity,
                Date = DateTime.UtcNow,
                Description = $"Aid approved: {aid.AidType} × {aid.Quantity} for {aid.Beneficiary?.FullName ?? $"#{aid.BeneficiaryId}"}",
                UserId = approverId
            };
            _context.FinancialLedgers.Add(expense);
        }

        try
        {
            // The IsApproved concurrency token and the shared save keep approval, stock, and audit atomic.
            await _context.SaveChangesAsUserAsync(approverId);
            return new(AidApprovalStatus.Approved, aid, ExpenseRecorded: expense != null);
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.Entry(aid).State = EntityState.Detached;
            _context.Entry(item).State = EntityState.Detached;
            if (expense != null)
                _context.Entry(expense).State = EntityState.Detached;
            return new(AidApprovalStatus.Conflict);
        }
    }

    public async Task<bool> RejectAidAsync(int aidId)
    {
        var aid = await _context.AidDistributions.FindAsync(aidId);
        if (aid == null || aid.IsApproved) return false;

        _context.AidDistributions.Remove(aid);
        await _context.SaveChangesAsync();
        return true;
    }
}
