using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Data;

namespace Scratch
{
    class Program
    {
        static async Task Main(string[] args)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql("Host=localhost;Database=ngodonation;Username=postgres;Password=postgres")
                .Options;

            using var db = new AppDbContext(options);
            var donations = await db.Donations.ToListAsync();
            foreach (var d in donations)
            {
                Console.WriteLine($"DonationId: {d.DonationId}, Amount: {d.Amount}, DateUtc: {d.Date:o}, DateLocal: {d.Date.ToLocalTime():o}");
            }
        }
    }
}
