using NgoDonation.Core.Entities;

namespace NgoDonation.Services.Interfaces;

public interface IDonationService
{
    Task<IEnumerable<Donation>> GetAllAsync();
    Task<bool> AddDonationAsync(Donation donation);
}
