using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Interfaces;
using System.Security.Cryptography;
using System.Text;

namespace NgoDonation.Services.Implementations;

public class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private const int MaxFailedAttempts = 5;
    private const int LockoutMinutes = 1;

    public AuthService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<(User? User, string? Error)> AuthenticateAsync(string email, string password)
    {
        var user = await _context.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email == email);

        if (user == null)
            return (null, "Invalid email or password.");

        // Lockout check
        if (user.LockoutEnd.HasValue && user.LockoutEnd > DateTime.UtcNow)
        {
            var remaining = (int)(user.LockoutEnd.Value - DateTime.UtcNow).TotalMinutes + 1;
            return (null, $"Account locked. Try again in {remaining} minute(s).");
        }

        if (!VerifyPassword(password, user.PasswordHash))
        {
            user.FailedAttempts++;
            if (user.FailedAttempts >= MaxFailedAttempts)
            {
                user.LockoutEnd = DateTime.UtcNow.AddMinutes(LockoutMinutes);
                user.FailedAttempts = 0;
                await _context.SaveChangesAsync();
                return (null, $"Too many failed attempts. Account locked for {LockoutMinutes} minutes.");
            }
            await _context.SaveChangesAsync();
            int remaining = MaxFailedAttempts - user.FailedAttempts;
            return (null, $"Invalid password. {remaining} attempt(s) remaining before lockout.");
        }

        // Successful login — reset counters
        user.FailedAttempts = 0;
        user.LockoutEnd = null;
        await _context.SaveChangesAsync();

        return (user, null);
    }

    public async Task<bool> RegisterAsync(User user, string password)
    {
        if (await _context.Users.AnyAsync(u => u.Email == user.Email))
            return false;

        user.PasswordHash = HashPassword(password);
        await _context.Users.AddAsync(user);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<string?> GeneratePasswordResetTokenAsync(string email)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null) return null;

        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        user.ResetToken = token;
        user.ResetTokenExpiry = DateTime.UtcNow.AddHours(1);
        await _context.SaveChangesAsync();
        return token;
    }

    public async Task<bool> ResetPasswordAsync(string token, string newPassword)
    {
        if (!IsPasswordStrong(newPassword)) return false;

        var user = await _context.Users.FirstOrDefaultAsync(u =>
            u.ResetToken == token && u.ResetTokenExpiry > DateTime.UtcNow);

        if (user == null) return false;

        user.PasswordHash = HashPassword(newPassword);
        user.ResetToken = null;
        user.ResetTokenExpiry = null;
        await _context.SaveChangesAsync();
        return true;
    }

    public static bool IsPasswordStrong(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8) return false;
        bool hasUpper = password.Any(char.IsUpper);
        bool hasLower = password.Any(char.IsLower);
        bool hasDigit = password.Any(char.IsDigit);
        bool hasSpecial = password.Any(c => "!@#$%^&*()_+-=[]{}|;':\",./<>?".Contains(c));
        return hasUpper && hasLower && hasDigit && hasSpecial;
    }

    private string HashPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }

    private bool VerifyPassword(string password, string hash)
    {
        return HashPassword(password) == hash;
    }
}
