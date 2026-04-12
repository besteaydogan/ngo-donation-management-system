using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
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

            // ── Schema migrations (idempotent raw SQL) ──────────────────────────
            ApplySchemaMigrations(context);

            // ── Seed: Roles + Admin user ─────────────────────────────────────────
            if (!context.Roles.Any())
            {
                var adminRole    = new Role { RoleName = "SystemAdmin" };
                var volunteerRole = new Role { RoleName = "Volunteer" };
                var auditorRole  = new Role { RoleName = "Auditor" };
                context.Roles.AddRange(adminRole, volunteerRole, auditorRole);
                context.SaveChanges();

                using var sha256 = SHA256.Create();
                var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes("Admin@123!"));
                var hash  = Convert.ToBase64String(bytes);

                context.Users.Add(new User
                {
                    FullName     = "System Admin",
                    Email        = "admin@ngo.org",
                    PasswordHash = hash,
                    RoleId       = adminRole.RoleId
                });
                context.SaveChanges();
            }

            // ── Seed: System Settings ────────────────────────────────────────────
            if (!context.SystemSettings.Any())
            {
                context.SystemSettings.AddRange(
                    new SystemSetting { KeyName = "ApprovalThresholdLimit", KeyValue = "1000" },
                    new SystemSetting { KeyName = "CurrencySymbol",         KeyValue = "₺"    }
                );
                context.SaveChanges();
            }

            // ── Seed: Inventory ──────────────────────────────────────────────────
            if (!context.Inventory.Any())
            {
                context.Inventory.Add(new InventoryItem { ItemName = "Cash", CurrentStock = 0 });
                context.SaveChanges();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SeedData] Error: {ex.Message}");
        }
    }

    private static void ApplySchemaMigrations(AppDbContext context)
    {
        var connStr = context.Database.GetConnectionString()
                      ?? "Host=localhost;Database=ngodonation;Username=postgres;Password=postgres";

        using var conn = new Npgsql.NpgsqlConnection(connStr);
        conn.Open();

        using var cmd = conn.CreateCommand();

        // 1) Users table — add brute-force & password-reset columns if missing
        cmd.CommandText = @"
            DO $$
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_name='Users' AND column_name='FailedAttempts') THEN
                    ALTER TABLE ""Users"" ADD COLUMN ""FailedAttempts"" integer NOT NULL DEFAULT 0;
                END IF;

                IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_name='Users' AND column_name='LockoutEnd') THEN
                    ALTER TABLE ""Users"" ADD COLUMN ""LockoutEnd"" timestamp with time zone;
                END IF;

                IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_name='Users' AND column_name='ResetToken') THEN
                    ALTER TABLE ""Users"" ADD COLUMN ""ResetToken"" text;
                END IF;

                IF NOT EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_name='Users' AND column_name='ResetTokenExpiry') THEN
                    ALTER TABLE ""Users"" ADD COLUMN ""ResetTokenExpiry"" timestamp with time zone;
                END IF;
            END$$;";
        cmd.ExecuteNonQuery();

        // 2) FinancialLedgers table — create if not exists
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS ""FinancialLedgers"" (
                ""Id""              serial PRIMARY KEY,
                ""TransactionType"" integer NOT NULL,
                ""Amount""          numeric NOT NULL,
                ""Date""            timestamp with time zone NOT NULL DEFAULT now(),
                ""Description""     text NOT NULL DEFAULT '',
                ""UserId""          integer REFERENCES ""Users""(""UserId"") ON DELETE SET NULL
            );";
        cmd.ExecuteNonQuery();
    }
}

