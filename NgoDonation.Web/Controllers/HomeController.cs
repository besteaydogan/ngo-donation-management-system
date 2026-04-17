using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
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
        decimal totalIncome = await _context.Donations.SumAsync(d => d.Amount);
        
        // Sum only approved cash-related aid distributions
        decimal totalExpense = await _context.AidDistributions
            .Where(a => a.IsApproved && (a.AidType.ToLower() == "cash aid" || a.AidType.ToLower() == "cash"))
            .SumAsync(a => a.Quantity);
            
        decimal totalCash = totalIncome - totalExpense;

        var currentMonth = DateTime.UtcNow.Month;
        var currentYear = DateTime.UtcNow.Year;

        int beneficiariesThisMonth = await _context.AidDistributions
            .Where(a => a.IsApproved && a.Date.Month == currentMonth && a.Date.Year == currentYear)
            .Select(a => a.BeneficiaryId)
            .Distinct()
            .CountAsync();

        int activeDonors = await _context.Donations
            .Select(d => d.DonorId)
            .Distinct()
            .CountAsync();
            
        int pendingRequests = await _context.AidDistributions.CountAsync(a => !a.IsApproved);

        var lastMovements = await _context.AuditLogs
            .Include(a => a.User)
            .OrderByDescending(a => a.Date)
            .Take(5)
            .ToListAsync();

        var twelveMonthsAgo = DateTime.Now.AddMonths(-11);
        var monthStart = new DateTime(twelveMonthsAgo.Year, twelveMonthsAgo.Month, 1, 0, 0, 0, DateTimeKind.Utc);

        var rawDonations = await _context.Donations
            .Where(d => d.Date >= monthStart)
            .ToListAsync();

        var monthLabels = new List<string>();
        var monthlyAmounts = new List<decimal>();
        for (int i = 11; i >= 0; i--)
        {
            var dtLocal = DateTime.Now.AddMonths(-i);
            monthLabels.Add(dtLocal.ToString("MMM yyyy"));
            var total = rawDonations
                .Where(d => d.Date.ToLocalTime().Year == dtLocal.Year && d.Date.ToLocalTime().Month == dtLocal.Month)
                .Sum(d => d.Amount);
            monthlyAmounts.Add(total);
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
