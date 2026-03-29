using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Web.Models;
using System.Security.Claims;

namespace NgoDonation.Web.Controllers;

[Authorize]
public class DonationController : Controller
{
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _env;

    public DonationController(AppDbContext context, IWebHostEnvironment env)
    {
        _context = context;
        _env = env;
    }

    // POST: /Donation/QuickAddDonor  (AJAX – returns JSON)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> QuickAddDonor(string fullName, string phone)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return Json(new { success = false, message = "Name is required." });

        var donor = new Donor
        {
            FullName = fullName.Trim(),
            Phone = phone?.Trim() ?? string.Empty
        };
        _context.Donors.Add(donor);
        await _context.SaveChangesAsync();
        return Json(new { success = true, id = donor.DonorId, name = donor.FullName });
    }

    // GET: /Donation
    public async Task<IActionResult> Index(string? q, int page = 1)
    {
        const int pageSize = 10;

        var query = _context.Donations
            .Include(d => d.Donor)
            .Include(d => d.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(d =>
                d.Donor.FullName.Contains(q) ||
                d.DonationId.ToString().Contains(q));
        }

        var totalCount = await query.CountAsync();

        var donations = await query
            .OrderByDescending(d => d.Date)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var model = new DonationListViewModel
        {
            Donations = donations,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            SearchQuery = q
        };

        return View(model);
    }

    // GET: /Donation/Details/5
    public async Task<IActionResult> Details(int id)
    {
        var donation = await _context.Donations
            .Include(d => d.Donor)
            .Include(d => d.User)
            .FirstOrDefaultAsync(d => d.DonationId == id);

        if (donation == null) return NotFound();

        return View(new DonationDetailViewModel { Donation = donation });
    }

    // GET: /Donation/Create
    public async Task<IActionResult> Create()
    {
        var model = new CreateDonationViewModel
        {
            Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync(),
            Date = DateTime.Today
        };
        return View(model);
    }

    // POST: /Donation/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateDonationViewModel model)
    {
        if (model.DonorId == 0 || model.Amount <= 0)
        {
            ModelState.AddModelError("", "Please select a donor and enter a valid amount.");
            model.Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync();
            return View(model);
        }

        try
        {
            string? receiptPath = null;
            if (model.Receipt != null && model.Receipt.Length > 0)
            {
                var uploadFolder = Path.Combine(_env.WebRootPath, "uploads", "receipts");
                Directory.CreateDirectory(uploadFolder);
                var fileName = $"{Guid.NewGuid()}{Path.GetExtension(model.Receipt.FileName)}";
                var filePath = Path.Combine(uploadFolder, fileName);
                using var stream = new FileStream(filePath, FileMode.Create);
                await model.Receipt.CopyToAsync(stream);
                receiptPath = $"/uploads/receipts/{fileName}";
            }

            var userIdClaim = User.Claims.FirstOrDefault(c => c.Type == "UserId")?.Value;
            int userId = int.TryParse(userIdClaim, out int uid) ? uid : 1;

            // Convert to UTC — PostgreSQL requires UTC timestamps
            var dateUtc = DateTime.SpecifyKind(model.Date == default ? DateTime.Today : model.Date, DateTimeKind.Utc);

            var donation = new Donation
            {
                Amount = model.Amount,
                Date = dateUtc,
                DonorId = model.DonorId,
                UserId = userId,
                ReceiptPath = receiptPath
            };

            _context.Donations.Add(donation);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Donation of {donation.Amount:N0} ₺ recorded successfully.";
            return RedirectToAction(nameof(Details), new { id = donation.DonationId });
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", $"Save failed: {ex.InnerException?.Message ?? ex.Message}");
            model.Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync();
            return View(model);
        }
    }


    // POST: /Donation/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var donation = await _context.Donations.FindAsync(id);
        if (donation != null)
        {
            _context.Donations.Remove(donation);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Donation deleted.";
        }
        return RedirectToAction(nameof(Index));
    }
}
