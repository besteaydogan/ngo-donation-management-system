using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Interfaces;

namespace NgoDonation.Services.Implementations;

public class DonationService : IDonationService
{
    private readonly AppDbContext _context;

    public DonationService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Donation>> GetAllAsync()
    {
        return await _context.Donations
            .Include(d => d.Donor)
            .Include(d => d.User)
            .ToListAsync();
    }

    public async Task<bool> AddDonationAsync(Donation donation)
    {
        // Add Cash stock equivalent to donation amount
        var cashItem = await _context.Inventory.FirstOrDefaultAsync(i => i.ItemName.ToLower() == "cash");
        if (cashItem == null)
        {
            cashItem = new InventoryItem { ItemName = "Cash", CurrentStock = 0 };
            _context.Inventory.Add(cashItem);
        }

        cashItem.CurrentStock += (int)donation.Amount;

        donation.Date = DateTime.UtcNow;
        await _context.Donations.AddAsync(donation);
        await _context.SaveChangesAsync();

        return true;
    }
}
