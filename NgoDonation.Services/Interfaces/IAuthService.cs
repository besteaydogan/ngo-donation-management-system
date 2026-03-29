using NgoDonation.Core.Entities;

namespace NgoDonation.Services.Interfaces;

public interface IAuthService
{
    Task<User?> AuthenticateAsync(string email, string password);
    Task<bool> RegisterAsync(User user, string password);
}
