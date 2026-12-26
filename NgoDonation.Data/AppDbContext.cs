using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Core.Interfaces;
using System.Text.Json;

namespace NgoDonation.Data;

public class AppDbContext : DbContext
{
    private readonly IUserSession? _userSession;

    public AppDbContext(DbContextOptions<AppDbContext> options, IUserSession? userSession = null) : base(options)
    {
        _userSession = userSession;
    }

    public DbSet<Role> Roles { get; set; } = null!;
    public DbSet<User> Users { get; set; } = null!;
    public DbSet<Donor> Donors { get; set; } = null!;
    public DbSet<Donation> Donations { get; set; } = null!;
    public DbSet<Beneficiary> Beneficiaries { get; set; } = null!;
    public DbSet<AidDistribution> AidDistributions { get; set; } = null!;
    public DbSet<InventoryItem> Inventory { get; set; } = null!;
    public DbSet<AuditLog> AuditLogs { get; set; } = null!;
    public DbSet<SystemSetting> SystemSettings { get; set; } = null!;
    public DbSet<FinancialLedger> FinancialLedgers { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        foreach (var relationship in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            relationship.DeleteBehavior = DeleteBehavior.Restrict;
        }

        modelBuilder.Entity<Role>().HasKey(r => r.RoleId);
        modelBuilder.Entity<User>().HasKey(u => u.UserId);
        modelBuilder.Entity<Donor>().HasKey(d => d.DonorId);
        modelBuilder.Entity<Donation>().HasKey(d => d.DonationId);
        modelBuilder.Entity<Beneficiary>().HasKey(b => b.BeneficiaryId);
        modelBuilder.Entity<AidDistribution>().HasKey(a => a.AidId);
        modelBuilder.Entity<AidDistribution>().Property(a => a.IsApproved).IsConcurrencyToken();
        modelBuilder.Entity<InventoryItem>().HasKey(i => i.ItemId);
        modelBuilder.Entity<AuditLog>().HasKey(a => a.LogId);
        modelBuilder.Entity<SystemSetting>().HasKey(s => s.SettingId);
        modelBuilder.Entity<FinancialLedger>().HasKey(f => f.Id);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email).IsUnique();
        
        modelBuilder.Entity<User>()
            .HasOne(u => u.Role)
            .WithMany(r => r.Users)
            .HasForeignKey(u => u.RoleId);

        modelBuilder.Entity<Donation>()
            .HasOne(d => d.Donor)
            .WithMany(dn => dn.Donations)
            .HasForeignKey(d => d.DonorId);

        modelBuilder.Entity<Donation>()
            .HasOne(d => d.User)
            .WithMany(u => u.Donations)
            .HasForeignKey(d => d.UserId);

        modelBuilder.Entity<AidDistribution>()
            .HasOne(a => a.Beneficiary)
            .WithMany(b => b.AidDistributions)
            .HasForeignKey(a => a.BeneficiaryId);

        modelBuilder.Entity<AidDistribution>()
            .HasOne(a => a.User)
            .WithMany(u => u.AidDistributions)
            .HasForeignKey(a => a.UserId);

        modelBuilder.Entity<AuditLog>()
            .HasOne(a => a.User)
            .WithMany(u => u.AuditLogs)
            .HasForeignKey(a => a.UserId);

        modelBuilder.Entity<FinancialLedger>()
            .HasOne(f => f.User)
            .WithMany()
            .HasForeignKey(f => f.UserId)
            .OnDelete(DeleteBehavior.SetNull);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesWithAuditAsync(null, cancellationToken);

    public Task<int> SaveChangesAsUserAsync(int userId, CancellationToken cancellationToken = default) =>
        SaveChangesWithAuditAsync(userId, cancellationToken);

    private async Task<int> SaveChangesWithAuditAsync(int? actingUserId, CancellationToken cancellationToken)
    {
        var auditLogs = CreateAuditLogs(actingUserId);
        AuditLogs.AddRange(auditLogs);

        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            foreach (var log in auditLogs)
                Entry(log).State = EntityState.Detached;
            throw;
        }
    }

    private List<AuditLog> CreateAuditLogs(int? actingUserId)
    {
        ChangeTracker.DetectChanges();
        
        var auditEntries = new List<AuditEntry>();
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog || entry.State == EntityState.Detached || entry.State == EntityState.Unchanged)
                continue;

            var auditEntry = new AuditEntry(entry)
            {
                TableName = entry.Entity.GetType().Name,
                UserId = actingUserId ?? _userSession?.GetCurrentUserId(),
                IpAddress = _userSession?.GetIpAddress()
            };
            
            auditEntries.Add(auditEntry);

            foreach (var property in entry.Properties)
            {
                if (property.IsTemporary)
                {
                    auditEntry.TemporaryProperties.Add(property);
                    continue;
                }

                string propertyName = property.Metadata.Name;
                if (property.Metadata.IsPrimaryKey())
                {
                    auditEntry.KeyValues[propertyName] = property.CurrentValue;
                    if (actingUserId.HasValue && entry.State == EntityState.Modified)
                        auditEntry.NewValues[propertyName] = property.CurrentValue;
                    continue;
                }

                switch (entry.State)
                {
                    case EntityState.Added:
                        auditEntry.NewValues[propertyName] = property.CurrentValue;
                        auditEntry.Action = "INSERT";
                        break;
                    case EntityState.Deleted:
                        auditEntry.OldValues[propertyName] = property.OriginalValue;
                        auditEntry.Action = "DELETE";
                        break;
                    case EntityState.Modified:
                        if (property.IsModified)
                        {
                            auditEntry.OldValues[propertyName] = property.OriginalValue;
                            auditEntry.NewValues[propertyName] = property.CurrentValue;
                            auditEntry.Action = "UPDATE";
                        }
                        break;
                }
            }
        }

        return auditEntries.Select(entry => entry.ToAudit()).ToList();
    }
}

public class AuditEntry
{
    public AuditEntry(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
    {
        Entry = entry;
    }

    public Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry Entry { get; }
    public int? UserId { get; set; }
    public string? IpAddress { get; set; }
    public string TableName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public Dictionary<string, object?> KeyValues { get; } = new Dictionary<string, object?>();
    public Dictionary<string, object?> OldValues { get; } = new Dictionary<string, object?>();
    public Dictionary<string, object?> NewValues { get; } = new Dictionary<string, object?>();
    public List<Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry> TemporaryProperties { get; } = new List<Microsoft.EntityFrameworkCore.ChangeTracking.PropertyEntry>();

    public AuditLog ToAudit()
    {
        var audit = new AuditLog
        {
            UserId = UserId,
            Action = Action,
            TableName = TableName,
            Date = DateTime.UtcNow,
            IpAddress = IpAddress,
            OldValues = OldValues.Count == 0 ? null : JsonSerializer.Serialize(OldValues),
            NewValues = NewValues.Count == 0 ? null : JsonSerializer.Serialize(NewValues)
        };
        return audit;
    }
}
