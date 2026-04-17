using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Interfaces;
using NgoDonation.Web.Models;

namespace NgoDonation.Web.Controllers;

[Authorize]
public class StockController : Controller
{
    private readonly AppDbContext _context;
    private readonly IEmailService _emailService;
    private const int LowStockThreshold = 10;

    public StockController(AppDbContext context, IEmailService emailService)
    {
        _context = context;
        _emailService = emailService;
    }

    // GET /Stock
    [Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
    public async Task<IActionResult> Index(string? q, int page = 1)
    {
        const int pageSize = 10;

        var query = _context.Inventory.AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(i => i.ItemName.Contains(q));
        }

        var totalCount = await query.CountAsync();
        var criticalCount = await _context.Inventory.CountAsync(i => i.CurrentStock <= LowStockThreshold);

        var items = await query
            .OrderBy(i => i.ItemName)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return View(new StockListViewModel
        {
            Items = items,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            SearchQuery = q,
            CriticalCount = criticalCount
        });
    }

    // GET /Stock/Create
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public IActionResult Create() => View();

    // POST /Stock/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Create(string itemName, int initialStock)
    {
        if (string.IsNullOrWhiteSpace(itemName))
        {
            TempData["Error"] = "Item name is required.";
            return RedirectToAction(nameof(Index));
        }

        // Duplicate check
        if (await _context.Inventory.AnyAsync(i => i.ItemName == itemName.Trim()))
        {
            TempData["Error"] = $"An item named '{itemName.Trim()}' already exists.";
            return RedirectToAction(nameof(Index));
        }

        _context.Inventory.Add(new InventoryItem
        {
            ItemName = itemName.Trim(),
            CurrentStock = Math.Max(0, initialStock)
        });
        await _context.SaveChangesAsync();

        TempData["Success"] = $"'{itemName.Trim()}' added to inventory with {Math.Max(0, initialStock)} units.";
        return RedirectToAction(nameof(Index));
    }

    // POST /Stock/Delete/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _context.Inventory.FindAsync(id);
        if (item != null)
        {
            _context.Inventory.Remove(item);
            await _context.SaveChangesAsync();
            TempData["Success"] = $"'{item.ItemName}' removed from inventory.";
        }
        return RedirectToAction(nameof(Index));
    }

    // POST /Stock/UpdateQuantity
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> UpdateQuantity(int id, int quantity)
    {
        var item = await _context.Inventory.FindAsync(id);
        if (item != null)
        {
            var oldStock = item.CurrentStock;
            item.CurrentStock = Math.Max(0, quantity);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"'{item.ItemName}' stock updated to {item.CurrentStock}.";

            // ── Stock alert email if new stock falls at/below threshold ────────
            if (item.CurrentStock <= LowStockThreshold && oldStock > LowStockThreshold)
            {
                var adminEmail = await GetAdminEmailAsync();
                if (adminEmail != null)
                {
                    await _emailService.SendAsync(
                        adminEmail,
                        $"[NGO Alert] Low Stock: {item.ItemName}",
                        $"⚠️ Stock Alert\n\nItem: {item.ItemName}\nCurrent Stock: {item.CurrentStock} units\nThreshold: {LowStockThreshold} units\n\nPlease restock as soon as possible.\n\nNGO Donation System"
                    );
                }
            }
        }
        return RedirectToAction(nameof(Index));
    }

    // GET /Stock/Alerts
    [Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
    public async Task<IActionResult> Alerts()
    {
        var critical = await _context.Inventory
            .Where(i => i.CurrentStock <= LowStockThreshold)
            .OrderBy(i => i.CurrentStock)
            .ToListAsync();

        // ── Send email alert to admin when this page is visited with critical items ─
        if (critical.Any())
        {
            var adminEmail = await GetAdminEmailAsync();
            if (adminEmail != null)
            {
                var itemList = string.Join("\n", critical.Select(i => $"  - {i.ItemName}: {i.CurrentStock} units"));
                await _emailService.SendAsync(
                    adminEmail,
                    $"[NGO Alert] {critical.Count} Critical Stock Item(s)",
                    $"⚠️ The following items are below the minimum threshold ({LowStockThreshold} units):\n\n{itemList}\n\nPlease take immediate action.\n\nNGO Donation System"
                );
            }
        }

        return View(new StockAlertViewModel
        {
            CriticalItems = critical,
            LowStockThreshold = LowStockThreshold
        });
    }

    // ── Helper: fetch admin email from Users ─────────────────────────────────
    private async Task<string?> GetAdminEmailAsync()
    {
        var admin = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Role.RoleName == "SystemAdmin");
        return admin?.Email;
    }
}
