using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using System.Security.Cryptography;
using System.Text;

namespace NgoDonation.Web;

public static class SeedData
{
    public static void Initialize(WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        
        try
        {
            context.Database.EnsureCreated();

            if (!context.Roles.Any())
            {
                var adminRole = new Role { RoleName = "SystemAdmin" };
                var volunteerRole = new Role { RoleName = "Volunteer" };
                var auditorRole = new Role { RoleName = "Auditor" };
                context.Roles.AddRange(adminRole, volunteerRole, auditorRole);
                context.SaveChanges();

                using var sha256 = SHA256.Create();
                var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes("Admin@123!"));
                var hash = Convert.ToBase64String(bytes);

                context.Users.Add(new User
                {
                    FullName = "System Admin",
                    Email = "admin@ngo.org",
                    PasswordHash = hash,
                    RoleId = adminRole.RoleId
                });
                context.SaveChanges();
            }

            if (!context.SystemSettings.Any())
            {
                context.SystemSettings.Add(new SystemSetting { KeyName = "ApprovalThresholdLimit", KeyValue = "1000" });
                context.SystemSettings.Add(new SystemSetting { KeyName = "CurrencySymbol", KeyValue = "₺" });
                context.SaveChanges();
            }

            if (!context.Inventory.Any())
            {
                context.Inventory.Add(new InventoryItem { ItemName = "Cash", CurrentStock = 0 });
                context.SaveChanges();
            }
        }
        catch(Exception)
        {
            // DB probably not available, ignore
        }
    }
}
