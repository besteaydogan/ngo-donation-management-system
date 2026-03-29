using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Web.Models;

namespace NgoDonation.Web.Controllers;

[Authorize]
public class StockController : Controller
{
    private readonly AppDbContext _context;
    private const int LowStockThreshold = 10;

    public StockController(AppDbContext context)
    {
        _context = context;
    }

    // GET /Stock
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

    // POST /Stock/UpdateQuantity
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(int id, int quantity)
    {
        var item = await _context.Inventory.FindAsync(id);
        if (item != null)
        {
            item.CurrentStock = Math.Max(0, quantity);
            await _context.SaveChangesAsync();
            TempData["Success"] = $"'{item.ItemName}' stock updated to {item.CurrentStock}.";
        }
        return RedirectToAction(nameof(Index));
    }

    // GET /Stock/Alerts
    public async Task<IActionResult> Alerts()
    {
        var critical = await _context.Inventory
            .Where(i => i.CurrentStock <= LowStockThreshold)
            .OrderBy(i => i.CurrentStock)
            .ToListAsync();

        return View(new StockAlertViewModel
        {
            CriticalItems = critical,
            LowStockThreshold = LowStockThreshold
        });
    }
}
