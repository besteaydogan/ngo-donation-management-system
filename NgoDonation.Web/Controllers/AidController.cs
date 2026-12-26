using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Interfaces;
using NgoDonation.Web.Models;
using System.Security.Claims;

namespace NgoDonation.Web.Controllers;

[Authorize]
public class AidController : Controller
{
    private readonly AppDbContext _context;
    private readonly ISmsService _smsService;
    private readonly IEmailService _emailService;
    private readonly IAidDistributionService _aidService;

    public AidController(AppDbContext context, ISmsService smsService, IEmailService emailService, IAidDistributionService aidService)
    {
        _context = context;
        _smsService = smsService;
        _emailService = emailService;
        _aidService = aidService;
    }

    // GET /Aid
    [Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
    public async Task<IActionResult> Index(string? q, int page = 1)
    {
        const int pageSize = 10;

        var query = _context.AidDistributions
            .Include(a => a.Beneficiary)
            .Include(a => a.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(a =>
                a.Beneficiary.FullName.Contains(q) ||
                a.AidType.Contains(q));
        }

        var totalCount = await query.CountAsync();
        var items = await query
            .OrderByDescending(a => a.Date)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return View(new AidListViewModel
        {
            AidDistributions = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            SearchQuery = q
        });
    }

    // POST: /Aid/QuickAddBeneficiary  (AJAX – returns JSON)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> QuickAddBeneficiary(string fullName, string phone, string address)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return Json(new { success = false, message = "Full name is required." });

        var beneficiary = new Beneficiary
        {
            FullName = fullName.Trim(),
            Phone = phone?.Trim() ?? string.Empty,
            Address = address?.Trim() ?? string.Empty
        };
        _context.Beneficiaries.Add(beneficiary);
        await _context.SaveChangesAsync();
        return Json(new { success = true, id = beneficiary.BeneficiaryId, name = beneficiary.FullName });
    }

    // GET /Aid/Create
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Create()
    {
        return View(new CreateAidViewModel
        {
            Beneficiaries = await _context.Beneficiaries.OrderBy(b => b.FullName).ToListAsync(),
            Date = DateTime.Today
        });
    }

    // POST /Aid/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Create(CreateAidViewModel model)
    {
        if (model.BeneficiaryId == 0 || string.IsNullOrWhiteSpace(model.AidType))
        {
            ModelState.AddModelError("", "Please select a beneficiary and an aid type.");
            model.Beneficiaries = await _context.Beneficiaries.OrderBy(b => b.FullName).ToListAsync();
            return View(model);
        }

        try
        {
            var userIdClaim = User.Claims.FirstOrDefault(c => c.Type == "UserId")?.Value;
            int userId = int.TryParse(userIdClaim, out int uid) ? uid : 1;

            // PostgreSQL requires UTC timestamps
            var dateUtc = DateTime.SpecifyKind(model.Date == default ? DateTime.Today : model.Date, DateTimeKind.Utc);

            var aid = new AidDistribution
            {
                BeneficiaryId = model.BeneficiaryId,
                AidType = model.AidType,
                Quantity = model.Quantity > 0 ? model.Quantity : 1,
                Date = dateUtc,
                UserId = userId,
                IsApproved = false
            };

            _context.AidDistributions.Add(aid);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Aid request for '{model.AidType}' submitted and pending approval.";
            return RedirectToAction(nameof(Pending));
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", $"Save failed: {ex.InnerException?.Message ?? ex.Message}");
            model.Beneficiaries = await _context.Beneficiaries.OrderBy(b => b.FullName).ToListAsync();
            return View(model);
        }
    }

    // GET /Aid/Pending
    [Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
    public async Task<IActionResult> Pending()
    {
        var pending = await _context.AidDistributions
            .Include(a => a.Beneficiary)
            .Include(a => a.User)
            .Where(a => !a.IsApproved)
            .OrderByDescending(a => a.Date)
            .ToListAsync();

        return View(new PendingAidViewModel
        {
            PendingItems = pending,
            TotalPending = pending.Count
        });
    }

    // POST /Aid/Approve/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Approve(int id)
    {
        if (!int.TryParse(User.FindFirstValue("UserId"), out var approverId) || approverId <= 0)
            return Forbid();

        var approval = await _aidService.ApproveWithDetailsAsync(id, approverId);
        if (approval.Status != AidApprovalStatus.Approved)
        {
            TempData["Error"] = approval.Status switch
            {
                AidApprovalStatus.NotFound => "Aid request not found.",
                AidApprovalStatus.AlreadyApproved => "This aid request is already approved.",
                AidApprovalStatus.StockNotFound => $"No stock item named '{approval.Aid!.AidType}' was found. Please add it in the Stock module.",
                AidApprovalStatus.InsufficientStock => $"Insufficient stock for '{approval.Aid!.AidType}': available {approval.AvailableStock}, requested {approval.Aid.Quantity}.",
                _ => "This aid request changed during approval. Refresh the list to see its current status."
            };
            return RedirectToAction(nameof(Pending));
        }

        var aid = approval.Aid!;
        if (!string.IsNullOrWhiteSpace(aid.Beneficiary?.Phone))
        {
            await _smsService.SendAsync(aid.Beneficiary.Phone,
                $"Dear {aid.Beneficiary.FullName}, your aid request ({aid.AidType} x{aid.Quantity}) has been approved. Best regards.");
        }

        TempData["Success"] = approval.ExpenseRecorded
            ? "Aid request approved. FinancialLedger Expense recorded."
            : "Aid request approved.";
        return RedirectToAction(nameof(Pending));
    }

    // POST /Aid/Reject/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Reject(int id)
    {
        var aid = await _context.AidDistributions
            .Include(a => a.Beneficiary)
            .FirstOrDefaultAsync(a => a.AidId == id);

        if (aid != null)
        {
            var phone = aid.Beneficiary?.Phone;
            var beneficiaryName = aid.Beneficiary?.FullName ?? "Beneficiary";
            var aidType = aid.AidType;

            _context.AidDistributions.Remove(aid);
            await _context.SaveChangesAsync();

            // ── SMS notification to beneficiary ───────────────────────────────
            if (!string.IsNullOrWhiteSpace(phone))
            {
                await _smsService.SendAsync(phone,
                    $"Dear {beneficiaryName}, your {aidType} request could not be fulfilled at this time. Thank you for your understanding.");
            }

            TempData["Info"] = "Aid request rejected and removed.";
        }
        return RedirectToAction(nameof(Pending));
    }
}
