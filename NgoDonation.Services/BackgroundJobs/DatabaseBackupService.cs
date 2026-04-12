using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace NgoDonation.Services.BackgroundJobs;

public class DatabaseBackupService : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<DatabaseBackupService> _logger;

    public DatabaseBackupService(IConfiguration configuration, ILogger<DatabaseBackupService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Database Backup Service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = DateTime.Now;
            // Schedule: run at 03:00 every night
            var nextRun = DateTime.Today.AddHours(3);
            if (now >= nextRun)
                nextRun = nextRun.AddDays(1);

            var delay = nextRun - now;
            _logger.LogInformation("Next backup scheduled at {NextRun} (in {Delay:hh\\:mm\\:ss})", nextRun, delay);

            await Task.Delay(delay, stoppingToken);

            if (!stoppingToken.IsCancellationRequested)
                await RunBackupAsync();
        }
    }

    private async Task RunBackupAsync()
    {
        try
        {
            var connStr = _configuration.GetConnectionString("DefaultConnection")
                          ?? "Host=localhost;Database=ngodonation;Username=postgres;Password=postgres";

            // Parse host, db, user, password from conn string
            var parts = connStr.Split(';')
                .Select(p => p.Trim().Split('='))
                .Where(p => p.Length == 2)
                .ToDictionary(p => p[0].Trim().ToLower(), p => p[1].Trim());

            string host = parts.GetValueOrDefault("host", "localhost");
            string db   = parts.GetValueOrDefault("database", "ngodonation");
            string user = parts.GetValueOrDefault("username", "postgres");
            string pass = parts.GetValueOrDefault("password", "postgres");

            var backupDir = Path.Combine(AppContext.BaseDirectory, "Backups");
            Directory.CreateDirectory(backupDir);

            var isFullBackup = DateTime.Now.DayOfWeek == DayOfWeek.Sunday;
            var label = isFullBackup ? "FULL" : "DIFF";
            var fileName = $"backup_{label}_{DateTime.Now:yyyyMMdd_HHmm}.sql";
            var filePath = Path.Combine(backupDir, fileName);

            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "pg_dump",
                Arguments = $"-h {host} -U {user} -F p -f \"{filePath}\" {db}",
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                Environment = { ["PGPASSWORD"] = pass }
            };

            var process = System.Diagnostics.Process.Start(psi);
            if (process != null)
            {
                await process.WaitForExitAsync();
                if (process.ExitCode == 0)
                    _logger.LogInformation("[BACKUP] {Label} backup successful: {File}", label, filePath);
                else
                {
                    var err = await process.StandardError.ReadToEndAsync();
                    _logger.LogError("[BACKUP] Failed: {Error}", err);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[BACKUP] Backup process threw an exception.");
        }
    }
}
