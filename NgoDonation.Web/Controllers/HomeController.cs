using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Data;
using NgoDonation.Web.Models;
using System.Diagnostics;

namespace NgoDonation.Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly AppDbContext _context;

    public HomeController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var cashItem = await _context.Inventory.FirstOrDefaultAsync(i => i.ItemName.ToLower() == "cash");
        decimal totalCash = cashItem?.CurrentStock ?? 0;

        var currentMonth = DateTime.UtcNow.Month;
        var currentYear = DateTime.UtcNow.Year;

        int beneficiariesThisMonth = await _context.AidDistributions
            .Where(a => a.IsApproved && a.Date.Month == currentMonth && a.Date.Year == currentYear)
            .Select(a => a.BeneficiaryId)
            .Distinct()
            .CountAsync();

        int activeDonors = await _context.Donors.CountAsync();

        int pendingRequests = await _context.AidDistributions.CountAsync(a => !a.IsApproved);

        var lastMovements = await _context.AuditLogs
            .Include(a => a.User)
            .OrderByDescending(a => a.Date)
            .Take(5)
            .ToListAsync();

        var model = new DashboardViewModel
        {
            TotalCash = totalCash,
            BeneficiariesReachedThisMonth = beneficiariesThisMonth,
            ActiveDonors = activeDonors,
            PendingAidRequests = pendingRequests,
            RecentActivities = lastMovements.Select(a => new ActivityModel
            {
                User = a.User?.FullName ?? "System",
                Action = a.Action,
                Table = a.TableName,
                Date = a.Date
            }).ToList()
        };

        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
