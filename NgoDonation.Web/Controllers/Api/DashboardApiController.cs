using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Data;

namespace NgoDonation.Web.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
public class DashboardApiController : ControllerBase
{
    private readonly AppDbContext _context;

    public DashboardApiController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("metrics")]
    public async Task<IActionResult> GetMetrics()
    {
        decimal totalIncome = await _context.Donations.SumAsync(d => d.Amount);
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
            .Where(d => d.Date.Month == currentMonth && d.Date.Year == currentYear)
            .Select(d => d.DonorId)
            .Distinct()
            .CountAsync();
            
        int pendingRequests = await _context.AidDistributions.CountAsync(a => !a.IsApproved);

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

        var aidTypesRaw = await _context.AidDistributions
            .Where(a => a.IsApproved)
            .GroupBy(a => a.AidType)
            .Select(g => new { Type = g.Key, Count = g.Count() })
            .ToListAsync();

        return Ok(new
        {
            TotalCash = totalCash,
            BeneficiariesReachedThisMonth = beneficiariesThisMonth,
            ActiveDonors = activeDonors,
            PendingAidRequests = pendingRequests,
            ChartData = new 
            {
                Labels = monthLabels,
                Values = monthlyAmounts
            },
            AidTypeChartData = new
            {
                Labels = aidTypesRaw.Select(a => a.Type).ToList(),
                Values = aidTypesRaw.Select(a => a.Count).ToList()
            }
        });
    }

    [HttpGet("recent-activity")]
    public async Task<IActionResult> GetRecentActivity()
    {
        var lastMovements = await _context.AuditLogs
            .Include(a => a.User)
            .OrderByDescending(a => a.Date)
            .Take(5)
            .Select(a => new
            {
                User = a.User != null ? a.User.FullName : "System",
                a.Action,
                Table = a.TableName,
                a.Date
            })
            .ToListAsync();

        return Ok(lastMovements);
    }
}
