using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Implementations;

namespace NgoDonation.Tests;

public class AidDistributionServiceTests
{
    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private async Task<AppDbContext> SeedContextAsync()
    {
        var ctx = CreateContext();

        var role = new Role { RoleName = "Volunteer" };
        ctx.Roles.Add(role);

        var beneficiary = new Beneficiary
        {
            FullName = "Test Person",
            Phone = "05551234567",
            Address = "Test Address"
        };
        ctx.Beneficiaries.Add(beneficiary);

        var inventoryItem = new InventoryItem { ItemName = "Food Aid", CurrentStock = 100 };
        ctx.Inventory.Add(inventoryItem);

        var cashItem = new InventoryItem { ItemName = "Cash", CurrentStock = 5000 };
        ctx.Inventory.Add(cashItem);

        var systemSettings = new SystemSetting { KeyName = "ApprovalThresholdLimit", KeyValue = "1000" };
        ctx.SystemSettings.Add(systemSettings);

        await ctx.SaveChangesAsync();
        return ctx;
    }

    // ─── Request Aid Tests ───────────────────────────────────────────────────

    [Fact]
    public async Task RequestAid_SufficientStock_ReturnsTrue()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        var result = await service.RequestAidAsync(beneficiary.BeneficiaryId, "Food Aid", 5, 1);

        Assert.True(result);
    }

    [Fact]
    public async Task RequestAid_InsufficientStock_ReturnsFalse()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        // Request more than available (100)
        var result = await service.RequestAidAsync(beneficiary.BeneficiaryId, "Food Aid", 999, 1);

        Assert.False(result);
    }

    [Fact]
    public async Task RequestAid_NonExistentItem_ReturnsFalse()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        var result = await service.RequestAidAsync(beneficiary.BeneficiaryId, "NonExistentItem", 1, 1);

        Assert.False(result);
    }

    [Fact]
    public async Task RequestAid_SmallQuantity_AutoApproved()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        // Quantity < 50 should be auto-approved for non-cash items
        await service.RequestAidAsync(beneficiary.BeneficiaryId, "Food Aid", 10, 1);

        var aid = await ctx.AidDistributions.FirstAsync();
        Assert.True(aid.IsApproved);
    }

    [Fact]
    public async Task RequestAid_BulkQuantity_RequiresApproval()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        // Quantity >= 50 for non-cash should require approval
        await service.RequestAidAsync(beneficiary.BeneficiaryId, "Food Aid", 50, 1);

        var aid = await ctx.AidDistributions.FirstAsync();
        Assert.False(aid.IsApproved);
    }

    // ─── Approve Aid Tests ───────────────────────────────────────────────────

    [Fact]
    public async Task ApproveAid_ValidPendingAid_ReturnsTrue()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        // Create a pending aid (bulk — requires approval)
        await service.RequestAidAsync(beneficiary.BeneficiaryId, "Food Aid", 50, 1);

        var aid = await ctx.AidDistributions.FirstAsync();
        Assert.False(aid.IsApproved); // Must be pending

        var result = await service.ApproveAidAsync(aid.AidId, 1);

        Assert.True(result);
        Assert.True(aid.IsApproved);
        var approvalLog = await ctx.AuditLogs.SingleAsync(log =>
            log.TableName == nameof(AidDistribution) && log.Action == "UPDATE");
        Assert.Equal(1, approvalLog.UserId);
    }

    [Fact]
    public async Task ApproveAid_AlreadyApproved_ReturnsFalse()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        // Small quantity → auto-approved
        await service.RequestAidAsync(beneficiary.BeneficiaryId, "Food Aid", 5, 1);

        var aid = await ctx.AidDistributions.FirstAsync();
        Assert.True(aid.IsApproved); // Already approved

        // Trying to approve again should return false
        var result = await service.ApproveAidAsync(aid.AidId, 1);
        Assert.False(result);
    }

    // ─── Reject Aid Tests ────────────────────────────────────────────────────

    [Fact]
    public async Task RejectAid_PendingAid_RemovesRecord()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        await service.RequestAidAsync(beneficiary.BeneficiaryId, "Food Aid", 50, 1);

        var aid = await ctx.AidDistributions.FirstAsync();
        var aidId = aid.AidId;

        var result = await service.RejectAidAsync(aidId);

        Assert.True(result);
        Assert.False(await ctx.AidDistributions.AnyAsync(a => a.AidId == aidId));
    }

    [Fact]
    public async Task RejectAid_AlreadyApproved_ReturnsFalse()
    {
        var ctx = await SeedContextAsync();
        var service = new AidDistributionService(ctx);

        var beneficiary = await ctx.Beneficiaries.FirstAsync();
        await service.RequestAidAsync(beneficiary.BeneficiaryId, "Food Aid", 5, 1);

        var aid = await ctx.AidDistributions.FirstAsync();
        // Already approved — should not be rejectable
        var result = await service.RejectAidAsync(aid.AidId);

        Assert.False(result);
    }
}
