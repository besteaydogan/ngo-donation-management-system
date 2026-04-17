using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Implementations;
using NgoDonation.Web.Models;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System.Drawing;
using System.Security.Claims;

namespace NgoDonation.Web.Controllers;

[Authorize]
public class DonationController : Controller
{
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _env;
    private readonly ICurrencyService _currencyService;

    public DonationController(AppDbContext context, IWebHostEnvironment env, ICurrencyService currencyService)
    {
        _context = context;
        _env = env;
        _currencyService = currencyService;
    }

    // POST: /Donation/QuickAddDonor  (AJAX – returns JSON)
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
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
    [Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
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
    [Authorize(Roles = "SystemAdmin,Auditor")]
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
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Create()
    {
        var model = new CreateDonationViewModel
        {
            Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync(),
            Date = DateTime.Today,
            Currencies = new List<string> { "TRY", "USD", "EUR", "GBP" }
        };
        return View(model);
    }

    // POST: /Donation/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Create(CreateDonationViewModel model)
    {
        if (model.DonorId == 0 || model.Amount <= 0)
        {
            ModelState.AddModelError("", "Please select a donor and enter a valid amount.");
            model.Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync();
            model.Currencies = new List<string> { "TRY", "USD", "EUR", "GBP" };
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

            // Currency conversion via TCMB
            string currency = model.Currency ?? "TRY";
            decimal amountInTry = await _currencyService.ConvertToTryAsync(model.Amount, currency);

            var dateUtc = DateTime.SpecifyKind(model.Date == default ? DateTime.Today : model.Date, DateTimeKind.Utc);

            var donation = new Donation
            {
                Amount = amountInTry,
                Date = dateUtc,
                DonorId = model.DonorId,
                UserId = userId,
                ReceiptPath = receiptPath
            };

            _context.Donations.Add(donation);

            // Record in FinancialLedger as Income
            _context.FinancialLedgers.Add(new FinancialLedger
            {
                TransactionType = TransactionType.Income,
                Amount = amountInTry,
                Date = dateUtc,
                Description = $"Donation from donor #{model.DonorId}" + (currency != "TRY" ? $" ({model.Amount} {currency})" : ""),
                UserId = userId
            });

            // Also keep the Cash inventory stock updated so it shows up in Stock page
            var cashItem = await _context.Inventory.FirstOrDefaultAsync(i => i.ItemName.ToLower() == "cash");
            if (cashItem != null)
            {
                cashItem.CurrentStock += (int)amountInTry;
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Donation of {amountInTry:N0} ₺ recorded successfully." +
                (currency != "TRY" ? $" (Converted from {model.Amount} {currency})" : "");
            return RedirectToAction(nameof(Details), new { id = donation.DonationId });
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", $"Save failed: {ex.InnerException?.Message ?? ex.Message}");
            model.Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync();
            model.Currencies = new List<string> { "TRY", "USD", "EUR", "GBP" };
            return View(model);
        }
    }

    // GET: /Donation/ExportExcel
    [Authorize(Roles = "SystemAdmin,Auditor")]
    public async Task<IActionResult> ExportExcel(string? from, string? to)
    {
        ExcelPackage.License.SetNonCommercialOrganization("NGO Donation System");

        var query = _context.Donations
            .Include(d => d.Donor)
            .Include(d => d.User)
            .AsQueryable();

        if (DateTime.TryParse(from, out var fromDate))
            query = query.Where(d => d.Date >= fromDate.ToUniversalTime());
        if (DateTime.TryParse(to, out var toDate))
            query = query.Where(d => d.Date <= toDate.AddDays(1).ToUniversalTime());

        var donations = await query.OrderByDescending(d => d.Date).ToListAsync();

        using var package = new ExcelPackage();
        var ws = package.Workbook.Worksheets.Add("Donations");

        // Header row style
        ws.Row(1).Height = 20;
        var headerRange = ws.Cells[1, 1, 1, 6];
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Fill.PatternType = ExcelFillStyle.Solid;
        headerRange.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(168, 35, 35)); // #A82323
        headerRange.Style.Font.Color.SetColor(Color.White);

        ws.Cells[1, 1].Value = "ID";
        ws.Cells[1, 2].Value = "Donor";
        ws.Cells[1, 3].Value = "Amount (₺)";
        ws.Cells[1, 4].Value = "Date";
        ws.Cells[1, 5].Value = "Recorded By";
        ws.Cells[1, 6].Value = "Receipt";

        for (int i = 0; i < donations.Count; i++)
        {
            int row = i + 2;
            var d = donations[i];
            ws.Cells[row, 1].Value = d.DonationId;
            ws.Cells[row, 2].Value = d.Donor?.FullName ?? "-";
            ws.Cells[row, 3].Value = d.Amount;
            ws.Cells[row, 3].Style.Numberformat.Format = "#,##0.00";
            ws.Cells[row, 4].Value = d.Date.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
            ws.Cells[row, 5].Value = d.User?.FullName ?? "-";
            ws.Cells[row, 6].Value = d.ReceiptPath != null ? "Yes" : "No";

            if (i % 2 == 1)
            {
                ws.Cells[row, 1, row, 6].Style.Fill.PatternType = ExcelFillStyle.Solid;
                ws.Cells[row, 1, row, 6].Style.Fill.BackgroundColor.SetColor(Color.FromArgb(242, 242, 229));
            }
        }

        // Summary row
        int sumRow = donations.Count + 2;
        ws.Cells[sumRow, 2].Value = "TOTAL";
        ws.Cells[sumRow, 2].Style.Font.Bold = true;
        ws.Cells[sumRow, 3].Formula = $"SUM(C2:C{donations.Count + 1})";
        ws.Cells[sumRow, 3].Style.Font.Bold = true;
        ws.Cells[sumRow, 3].Style.Numberformat.Format = "#,##0.00";

        ws.Cells[ws.Dimension.Address].AutoFitColumns();

        var bytes = package.GetAsByteArray();
        var fileName = $"donations_{DateTime.Now:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }

    // GET: /Donation/Edit/5
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Edit(int id)
    {
        var donation = await _context.Donations.FindAsync(id);
        if (donation == null) return NotFound();

        var model = new EditDonationViewModel
        {
            DonationId = donation.DonationId,
            DonorId = donation.DonorId,
            Amount = donation.Amount,
            Date = donation.Date.ToLocalTime(), // map cleanly for the form
            Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync()
        };

        return View(model);
    }

    // POST: /Donation/Edit/5
    [HttpPost, ActionName("Edit")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> EditPost(int id, EditDonationViewModel model)
    {
        if (id != model.DonationId) return BadRequest();

        if (model.DonorId == 0 || model.Amount <= 0)
        {
            ModelState.AddModelError("", "Please select a donor and enter a valid amount.");
            model.Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync();
            return View(model);
        }

        var donation = await _context.Donations.FindAsync(id);
        if (donation == null) return NotFound();

        try
        {
            var oldAmount = donation.Amount;
            
            string currency = model.Currency ?? "TRY";
            decimal amountInTry = await _currencyService.ConvertToTryAsync(model.Amount, currency);

            var dateUtc = DateTime.SpecifyKind(model.Date == default ? donation.Date : model.Date, DateTimeKind.Utc);

            donation.DonorId = model.DonorId;
            donation.Amount = amountInTry;
            donation.Date = dateUtc;

            // Handle Receipt upload
            if (model.Receipt != null && model.Receipt.Length > 0)
            {
                var uploadFolder = Path.Combine(_env.WebRootPath, "uploads", "receipts");
                Directory.CreateDirectory(uploadFolder);
                var fileName = $"{Guid.NewGuid()}{Path.GetExtension(model.Receipt.FileName)}";
                var filePath = Path.Combine(uploadFolder, fileName);
                using var stream = new FileStream(filePath, FileMode.Create);
                await model.Receipt.CopyToAsync(stream);
                donation.ReceiptPath = $"/uploads/receipts/{fileName}";
            }

            // Update FinancialLedger
            var ledgerEntry = await _context.FinancialLedgers.FirstOrDefaultAsync(f => f.Date == donation.Date && f.Amount == oldAmount && f.TransactionType == TransactionType.Income);
            if (ledgerEntry != null)
            {
                ledgerEntry.Amount = amountInTry;
                ledgerEntry.Date = dateUtc;
            }

            // Update Cash Inventory
            var cashItem = await _context.Inventory.FirstOrDefaultAsync(i => i.ItemName.ToLower() == "cash");
            if (cashItem != null)
            {
                cashItem.CurrentStock = cashItem.CurrentStock - (int)oldAmount + (int)amountInTry;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Donation updated successfully.";
            return RedirectToAction(nameof(Details), new { id = donation.DonationId });
        }
        catch (Exception ex)
        {
            ModelState.AddModelError("", $"Update failed: {ex.Message}");
            model.Donors = await _context.Donors.OrderBy(d => d.FullName).ToListAsync();
            return View(model);
        }
    }

    // POST: /Donation/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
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
