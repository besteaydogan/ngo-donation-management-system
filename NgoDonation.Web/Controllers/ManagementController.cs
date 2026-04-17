using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Web.Models;
using System.Security.Cryptography;
using System.Text;

namespace NgoDonation.Web.Controllers;

[Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
public class ManagementController : Controller
{
    private readonly AppDbContext _context;

    public ManagementController(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(string? tab)
    {
        ViewData["Title"] = "Management";
        
        var isSystemAdmin = User.IsInRole("SystemAdmin");
        if (!isSystemAdmin) 
        {
            tab = "logs"; // Auditors can only see logs
        }

        ViewData["ActiveTab"] = tab ?? "users";

        var users = new List<User>();
        if (isSystemAdmin)
        {
            users = await _context.Users
                .Include(u => u.Role)
                .OrderByDescending(u => u.UserId)
                .ToListAsync();
        }

        var settings = new List<SystemSetting>();
        if (isSystemAdmin)
        {
            settings = await _context.SystemSettings.ToListAsync();
        }

        var auditLogs = await _context.AuditLogs
            .Include(a => a.User)
            .OrderByDescending(a => a.Date)
            .Take(20)
            .ToListAsync();

        var roles = new List<Role>();
        if (isSystemAdmin)
        {
            roles = await _context.Roles.ToListAsync();
        }
        ViewData["Roles"] = roles;

        var model = new ManagementViewModel
        {
            Users = users,
            Settings = settings,
            AuditLogs = auditLogs.Select(a => new ActivityModel
            {
                User = a.User?.FullName ?? "System",
                Action = a.Action,
                Table = a.TableName,
                Date = a.Date
            }).ToList()
        };

        return View(model);
    }

    // POST: Add new user
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> AddUser(string fullName, string email, string password, int roleId)
    {
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
        {
            TempData["UserError"] = "Full name and email are required.";
            return RedirectToAction("Index", new { tab = "users" });
        }

        // Password strength policy
        if (string.IsNullOrWhiteSpace(password) || !NgoDonation.Services.Implementations.AuthService.IsPasswordStrong(password))
        {
            TempData["UserError"] = "Password must be at least 8 characters and include uppercase, lowercase, number, and special character (!@#$%...)";
            return RedirectToAction("Index", new { tab = "users" });
        }

        if (await _context.Users.AnyAsync(u => u.Email == email))
        {
            TempData["UserError"] = $"Email '{email}' is already in use.";
            return RedirectToAction("Index", new { tab = "users" });
        }

        // Password hash using Base64 string to match AuthService
        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password ?? "Admin@123!")));

        var user = new User
        {
            FullName = fullName.Trim(),
            Email = email.Trim().ToLower(),
            PasswordHash = hash,
            RoleId = roleId > 0 ? roleId : 2  // fallback to Staff role
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        TempData["UserSuccess"] = $"User '{user.FullName}' created successfully.";
        return RedirectToAction("Index", new { tab = "users" });
    }

    // POST: Delete user
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await _context.Users.FindAsync(id);
        if (user != null)
        {
            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
            TempData["UserSuccess"] = "User removed.";
        }
        return RedirectToAction("Index", new { tab = "users" });
    }

    // POST: Update setting
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> UpdateSetting(string keyName, string keyValue)
    {
        var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.KeyName == keyName);
        if (setting != null)
        {
            setting.KeyValue = keyValue;
            await _context.SaveChangesAsync();
            TempData["SettingSuccess"] = $"{keyName} updated successfully.";
        }
        return RedirectToAction("Index", new { tab = "settings" });
    }
}
