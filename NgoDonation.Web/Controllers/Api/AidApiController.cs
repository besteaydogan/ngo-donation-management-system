using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Interfaces;

namespace NgoDonation.Web.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
public class AidApiController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ISmsService _smsService;

    public AidApiController(AppDbContext context, ISmsService smsService)
    {
        _context = context;
        _smsService = smsService;
    }

    [HttpGet("pending")]
    public async Task<IActionResult> GetPendingAids()
    {
        var pending = await _context.AidDistributions
            .Include(a => a.Beneficiary)
            .Where(a => !a.IsApproved)
            .OrderByDescending(a => a.Date)
            .Select(a => new
            {
                a.AidId,
                a.AidType,
                a.Quantity,
                a.Date,
                BeneficiaryName = a.Beneficiary.FullName
            })
            .ToListAsync();

        return Ok(pending);
    }

    [HttpPost("quick-add-beneficiary")]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> QuickAddBeneficiary([FromBody] AddBeneficiaryRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            return BadRequest("Full name is required.");

        var beneficiary = new Beneficiary
        {
            FullName = request.FullName.Trim(),
            Phone = request.Phone?.Trim() ?? string.Empty,
            Address = request.Address?.Trim() ?? string.Empty
        };
        _context.Beneficiaries.Add(beneficiary);
        await _context.SaveChangesAsync();
        return Ok(new { success = true, id = beneficiary.BeneficiaryId, name = beneficiary.FullName });
    }

    [HttpPost]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> CreateAidRequest([FromBody] CreateAidRequest request)
    {
        if (request.BeneficiaryId <= 0 || string.IsNullOrWhiteSpace(request.AidType))
            return BadRequest("Valid beneficiary and aid type required.");

        var userIdClaim = User.Claims.FirstOrDefault(c => c.Type == "UserId")?.Value;
        int userId = int.TryParse(userIdClaim, out int uid) ? uid : 1;
        var dateUtc = DateTime.UtcNow;

        var aid = new AidDistribution
        {
            BeneficiaryId = request.BeneficiaryId,
            AidType = request.AidType,
            Quantity = request.Quantity > 0 ? request.Quantity : 1,
            Date = dateUtc,
            UserId = userId,
            IsApproved = false
        };

        _context.AidDistributions.Add(aid);
        await _context.SaveChangesAsync();

        return Ok(new { success = true, aidId = aid.AidId });
    }

    [HttpPost("{id}/approve")]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> ApproveAid(int id)
    {
        var aid = await _context.AidDistributions
            .Include(a => a.Beneficiary)
            .FirstOrDefaultAsync(a => a.AidId == id);

        if (aid == null) return NotFound("Aid request not found.");
        if (aid.IsApproved) return BadRequest("Already approved.");

        var inventoryItem = await _context.Inventory.FirstOrDefaultAsync(i => i.ItemName == aid.AidType || (aid.AidType == "Cash Aid" && i.ItemName == "Cash"));
        
        if (inventoryItem == null) return BadRequest($"Stock item '{aid.AidType}' not found.");
        if (inventoryItem.CurrentStock < aid.Quantity) return BadRequest($"Insufficient stock. Available: {inventoryItem.CurrentStock}");

        var userIdClaim = User.Claims.FirstOrDefault(c => c.Type == "UserId")?.Value;
        int userId = int.TryParse(userIdClaim, out int uid) ? uid : 1;

        aid.IsApproved = true;
        inventoryItem.CurrentStock -= (int)aid.Quantity;

        if (inventoryItem.ItemName.ToLower() == "cash")
        {
            _context.FinancialLedgers.Add(new FinancialLedger
            {
                TransactionType = TransactionType.Expense,
                Amount = aid.Quantity,
                Date = DateTime.UtcNow,
                Description = $"API Aid approved: {aid.AidType} × {aid.Quantity} for {aid.Beneficiary?.FullName ?? $"#{aid.BeneficiaryId}"}",
                UserId = userId
            });
        }

        await _context.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(aid.Beneficiary?.Phone))
        {
            await _smsService.SendAsync(aid.Beneficiary.Phone,
                $"Dear {aid.Beneficiary.FullName}, your aid request has been approved.");
        }

        return Ok(new { success = true });
    }

    [HttpPost("{id}/reject")]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> RejectAid(int id)
    {
        var aid = await _context.AidDistributions
            .Include(a => a.Beneficiary)
            .FirstOrDefaultAsync(a => a.AidId == id);

        if (aid == null) return NotFound("Aid request not found.");

        var phone = aid.Beneficiary?.Phone;
        var name = aid.Beneficiary?.FullName ?? "Beneficiary";
        var type = aid.AidType;

        _context.AidDistributions.Remove(aid);
        await _context.SaveChangesAsync();

        if (!string.IsNullOrWhiteSpace(phone))
        {
            await _smsService.SendAsync(phone,
                $"Dear {name}, your {type} request has been declined.");
        }

        return Ok(new { success = true });
    }
}

public class AddBeneficiaryRequest
{
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
}

public class CreateAidRequest
{
    public int BeneficiaryId { get; set; }
    public string AidType { get; set; } = string.Empty;
    public int Quantity { get; set; }
}
