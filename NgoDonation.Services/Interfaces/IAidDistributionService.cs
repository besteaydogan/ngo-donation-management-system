using NgoDonation.Core.Entities;

namespace NgoDonation.Services.Interfaces;

public interface IAidDistributionService
{
    Task<IEnumerable<AidDistribution>> GetAllAsync();
    Task<AidDistribution?> GetByIdAsync(int aidId);
    Task<bool> RequestAidAsync(int beneficiaryId, string aidType, int quantity, int volunteerId);
    Task<bool> ApproveAidAsync(int aidId, int adminId);
    Task<bool> RejectAidAsync(int aidId);
}
