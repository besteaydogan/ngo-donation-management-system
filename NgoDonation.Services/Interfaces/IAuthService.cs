using NgoDonation.Core.Entities;

namespace NgoDonation.Services.Interfaces;

public interface IAuthService
{
    Task<(User? User, string? Error)> AuthenticateAsync(string email, string password);
    Task<bool> RegisterAsync(User user, string password);
    Task<string?> GeneratePasswordResetTokenAsync(string email);
    Task<bool> ResetPasswordAsync(string token, string newPassword);
}
