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
        // KPI Cards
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

        // Chart: Last 6 months donations
        var sixMonthsAgo = DateTime.UtcNow.AddMonths(-5);
        var monthStart = new DateTime(sixMonthsAgo.Year, sixMonthsAgo.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var monthlyDonationsRaw = await _context.Donations
            .Where(d => d.Date >= monthStart)
            .GroupBy(d => new { d.Date.Year, d.Date.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(d => d.Amount) })
            .ToListAsync();

        var monthLabels = new List<string>();
        var monthlyAmounts = new List<decimal>();
        for (int i = 5; i >= 0; i--)
        {
            var dt = DateTime.UtcNow.AddMonths(-i);
            monthLabels.Add(dt.ToString("MMM yyyy"));
            var monthData = monthlyDonationsRaw.FirstOrDefault(m => m.Year == dt.Year && m.Month == dt.Month);
            monthlyAmounts.Add(monthData?.Total ?? 0);
        }

        // Chart: Aid type distribution (approved only)
        var aidTypesRaw = await _context.AidDistributions
            .Where(a => a.IsApproved)
            .GroupBy(a => a.AidType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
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
            }).ToList(),
            MonthLabels = monthLabels,
            MonthlyDonations = monthlyAmounts,
            AidTypeLabels = aidTypesRaw.Select(a => a.Type).ToList(),
            AidTypeCounts = aidTypesRaw.Select(a => a.Count).ToList()
        };

        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
