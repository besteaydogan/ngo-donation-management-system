using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Data;

namespace NgoDonation.Web.ViewComponents;

public class NotificationItem
{
    public string Icon { get; set; } = "";
    public string IconBg { get; set; } = "";
    public string IconColor { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Time { get; set; } = "";
    public bool IsRead { get; set; }
    public string Url { get; set; } = "#";
}

public class NotificationBellViewModel
{
    public List<NotificationItem> Notifications { get; set; } = new();
    public int UnreadCount => Notifications.Count(n => !n.IsRead);
}

public class NotificationBellViewComponent : ViewComponent
{
    private readonly AppDbContext _context;

    public NotificationBellViewComponent(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var notifications = new List<NotificationItem>();

        // --- Pending Aid Approvals ---
        var pendingAid = await _context.AidDistributions
            .Where(a => !a.IsApproved)
            .CountAsync();
        if (pendingAid > 0)
        {
            notifications.Add(new NotificationItem
            {
                Icon = "pending_actions",
                IconBg = "bg-amber-100 dark:bg-amber-900/30",
                IconColor = "text-amber-600 dark:text-amber-400",
                Title = "Pending Aid Approvals",
                Body = $"{pendingAid} aid request{(pendingAid > 1 ? "s" : "")} waiting for admin approval.",
                Time = "Now",
                IsRead = false,
                Url = "/Aid/Pending"
            });
        }

        // --- Low Stock Alerts ---
        var lowStock = await _context.Inventory
            .Where(i => i.CurrentStock <= 10)
            .CountAsync();
        if (lowStock > 0)
        {
            notifications.Add(new NotificationItem
            {
                Icon = "warning",
                IconBg = "bg-red-100 dark:bg-red-900/30",
                IconColor = "text-red-600 dark:text-red-400",
                Title = "Critical Stock Alert",
                Body = $"{lowStock} inventory item{(lowStock > 1 ? "s" : "")} below minimum threshold.",
                Time = "Now",
                IsRead = false,
                Url = "/Stock"
            });
        }

        // --- Recent Donations (last 24h) ---
        var since = DateTime.UtcNow.AddHours(-24);
        var recentDonations = await _context.Donations
            .Where(d => d.Date >= since)
            .CountAsync();
        if (recentDonations > 0)
        {
            notifications.Add(new NotificationItem
            {
                Icon = "volunteer_activism",
                IconBg = "bg-green-100 dark:bg-green-900/30",
                IconColor = "text-green-600 dark:text-green-400",
                Title = "Recent Donations",
                Body = $"{recentDonations} new donation{(recentDonations > 1 ? "s" : "")} recorded in the last 24 hours.",
                Time = "24h",
                IsRead = true,
                Url = "/Donation"
            });
        }

        // --- New Users (last 7 days) ---
        var since7 = DateTime.UtcNow.AddDays(-7);
        var recentLogs = await _context.AuditLogs
            .Where(a => a.Date >= since7 && a.TableName == "User" && a.Action == "INSERT")
            .CountAsync();
        if (recentLogs > 0)
        {
            notifications.Add(new NotificationItem
            {
                Icon = "person_add",
                IconBg = "bg-blue-100 dark:bg-blue-900/30",
                IconColor = "text-blue-600 dark:text-blue-400",
                Title = "New Users Added",
                Body = $"{recentLogs} new user account{(recentLogs > 1 ? "s" : "")} created this week.",
                Time = "7d",
                IsRead = true,
                Url = "/Management?tab=users"
            });
        }

        // Fallback — always show a system info item if nothing else
        if (notifications.Count == 0)
        {
            notifications.Add(new NotificationItem
            {
                Icon = "check_circle",
                IconBg = "bg-emerald-100 dark:bg-emerald-900/30",
                IconColor = "text-emerald-600 dark:text-emerald-400",
                Title = "All Clear",
                Body = "No pending actions or alerts at the moment.",
                Time = "Now",
                IsRead = true
            });
        }

        return View(new NotificationBellViewModel { Notifications = notifications });
    }
}
