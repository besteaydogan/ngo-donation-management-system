using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Interfaces;
using NgoDonation.Services.Implementations;

namespace NgoDonation.Web.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
public class DonationApiController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ICurrencyService _currencyService;

    public DonationApiController(AppDbContext context, ICurrencyService currencyService)
    {
        _context = context;
        _currencyService = currencyService;
    }

    [HttpGet]
    public async Task<IActionResult> GetDonations()
    {
        var donations = await _context.Donations
            .Include(d => d.Donor)
            .OrderByDescending(d => d.Date)
            .Select(d => new
            {
                d.DonationId,
                d.Amount,
                d.Date,
                DonorName = d.Donor.FullName
            })
            .ToListAsync();

        return Ok(donations);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetDonation(int id)
    {
        var donation = await _context.Donations
            .Include(d => d.Donor)
            .Select(d => new
            {
                d.DonationId,
                d.Amount,
                d.Date,
                DonorName = d.Donor.FullName,
                d.ReceiptPath
            })
            .FirstOrDefaultAsync(d => d.DonationId == id);

        if (donation == null) return NotFound();
        return Ok(donation);
    }

    [HttpPost("quick-add-donor")]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> QuickAddDonor([FromBody] AddDonorRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            return BadRequest("Name is required.");

        var donor = new Donor
        {
            FullName = request.FullName.Trim(),
            Phone = request.Phone?.Trim() ?? string.Empty
        };
        _context.Donors.Add(donor);
        await _context.SaveChangesAsync();
        return Ok(new { success = true, id = donor.DonorId, name = donor.FullName });
    }

    [HttpPost]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> CreateDonation([FromBody] CreateDonationRequest request)
    {
        if (request.DonorId <= 0 || request.Amount <= 0)
            return BadRequest("Valid donor and positive amount required.");

        var userIdClaim = User.Claims.FirstOrDefault(c => c.Type == "UserId")?.Value;
        int userId = int.TryParse(userIdClaim, out int uid) ? uid : 1;

        string currency = string.IsNullOrWhiteSpace(request.Currency) ? "TRY" : request.Currency;
        decimal amountInTry = await _currencyService.ConvertToTryAsync(request.Amount, currency);
        var dateUtc = DateTime.UtcNow;

        var donation = new Donation
        {
            Amount = amountInTry,
            Date = dateUtc,
            DonorId = request.DonorId,
            UserId = userId
        };

        _context.Donations.Add(donation);

        // Record in FinancialLedger
        _context.FinancialLedgers.Add(new FinancialLedger
        {
            TransactionType = TransactionType.Income,
            Amount = amountInTry,
            Date = dateUtc,
            Description = $"API Donation from donor #{request.DonorId}" + (currency != "TRY" ? $" ({request.Amount} {currency})" : ""),
            UserId = userId
        });

        // Increase Cash inventory
        var cashItem = await _context.Inventory.FirstOrDefaultAsync(i => i.ItemName.ToLower() == "cash");
        if (cashItem != null)
        {
            cashItem.CurrentStock += (int)amountInTry;
        }

        await _context.SaveChangesAsync();
        return Ok(new { success = true, donationId = donation.DonationId, amountTry = amountInTry });
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> UpdateDonation(int id, [FromBody] UpdateDonationRequest request)
    {
        var donation = await _context.Donations.FindAsync(id);
        if (donation == null) return NotFound("Donation not found.");
        
        if (request.DonorId <= 0 || request.Amount <= 0)
            return BadRequest("Valid donor and positive amount required.");

        var oldAmount = donation.Amount;
        string currency = string.IsNullOrWhiteSpace(request.Currency) ? "TRY" : request.Currency;
        decimal amountInTry = await _currencyService.ConvertToTryAsync(request.Amount, currency);

        donation.DonorId = request.DonorId;
        donation.Amount = amountInTry;

        // Update FinancialLedger
        var ledgerEntry = await _context.FinancialLedgers.FirstOrDefaultAsync(f => f.Date == donation.Date && f.Amount == oldAmount && f.TransactionType == TransactionType.Income);
        if (ledgerEntry != null)
        {
            ledgerEntry.Amount = amountInTry;
            ledgerEntry.Description = $"API Donation Updated: from donor #{request.DonorId}" + (currency != "TRY" ? $" ({request.Amount} {currency})" : "");
        }

        // Update Cash inventory
        var cashItem = await _context.Inventory.FirstOrDefaultAsync(i => i.ItemName.ToLower() == "cash");
        if (cashItem != null)
        {
            cashItem.CurrentStock = cashItem.CurrentStock - (int)oldAmount + (int)amountInTry;
        }

        await _context.SaveChangesAsync();
        return Ok(new { success = true, donationId = donation.DonationId, amountTry = amountInTry });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> DeleteDonation(int id)
    {
        var donation = await _context.Donations.FindAsync(id);
        if (donation == null) return NotFound();

        _context.Donations.Remove(donation);
        await _context.SaveChangesAsync();
        return Ok(new { success = true });
    }
}

public class AddDonorRequest
{
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
}

public class CreateDonationRequest
{
    public int DonorId { get; set; }
    public decimal Amount { get; set; }
    public string? Currency { get; set; }
}

public class UpdateDonationRequest
{
    public int DonorId { get; set; }
    public decimal Amount { get; set; }
    public string? Currency { get; set; }
}
