using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Implementations;

namespace NgoDonation.Tests;

public class AuthServiceTests
{
    private AppDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private async Task<AppDbContext> CreateContextWithUser(string email, string password)
    {
        var ctx = CreateInMemoryContext();
        var role = new Role { RoleName = "Volunteer" };
        ctx.Roles.Add(role);
        await ctx.SaveChangesAsync();

        var service = new AuthService(ctx);
        await service.RegisterAsync(new User
        {
            FullName = "Test User",
            Email = email,
            RoleId = role.RoleId
        }, password);

        return ctx;
    }

    // --- Password Policy Tests ---

    [Fact]
    public void IsPasswordStrong_WeakPassword_ReturnsFalse()
    {
        Assert.False(AuthService.IsPasswordStrong("password"));
        Assert.False(AuthService.IsPasswordStrong("Pass1"));
        Assert.False(AuthService.IsPasswordStrong("Password1")); // no special char
        Assert.False(AuthService.IsPasswordStrong("Pass!@#$")); // no digit
    }

    [Fact]
    public void IsPasswordStrong_StrongPassword_ReturnsTrue()
    {
        Assert.True(AuthService.IsPasswordStrong("Admin@123!"));
        Assert.True(AuthService.IsPasswordStrong("Str0ng!Pass"));
        Assert.True(AuthService.IsPasswordStrong("Test#1234"));
    }

    // --- Authentication Tests ---

    [Fact]
    public async Task AuthenticateAsync_ValidCredentials_ReturnsUser()
    {
        var ctx = await CreateContextWithUser("valid@test.com", "Admin@123!");
        var service = new AuthService(ctx);

        var (user, error) = await service.AuthenticateAsync("valid@test.com", "Admin@123!");

        Assert.NotNull(user);
        Assert.Null(error);
        Assert.Equal("valid@test.com", user.Email);
    }

    [Fact]
    public async Task AuthenticateAsync_WrongPassword_ReturnsError()
    {
        var ctx = await CreateContextWithUser("test@test.com", "Admin@123!");
        var service = new AuthService(ctx);

        var (user, error) = await service.AuthenticateAsync("test@test.com", "WrongPass!");

        Assert.Null(user);
        Assert.NotNull(error);
        Assert.Contains("attempt", error, StringComparison.OrdinalIgnoreCase);
    }

    // --- Brute-Force Lockout Tests ---

    [Fact]
    public async Task AuthenticateAsync_FiveFailedAttempts_AccountLockedOut()
    {
        var ctx = await CreateContextWithUser("lockout@test.com", "Admin@123!");
        var service = new AuthService(ctx);

        string? lastError = null;
        for (int i = 0; i < 5; i++)
        {
            var (_, error) = await service.AuthenticateAsync("lockout@test.com", "WrongPass!");
            lastError = error;
        }

        // After 5 failures account should be locked
        var (userAfterLock, lockError) = await service.AuthenticateAsync("lockout@test.com", "Admin@123!");
        Assert.Null(userAfterLock);
        Assert.NotNull(lockError);
        Assert.Contains("locked", lockError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AuthenticateAsync_ValidLogin_ResetsCounts()
    {
        var ctx = await CreateContextWithUser("resetcount@test.com", "Admin@123!");
        var service = new AuthService(ctx);

        // Fail twice
        await service.AuthenticateAsync("resetcount@test.com", "wrong1");
        await service.AuthenticateAsync("resetcount@test.com", "wrong2");

        // Succeed
        var (user, _) = await service.AuthenticateAsync("resetcount@test.com", "Admin@123!");
        Assert.NotNull(user);

        // FailedAttempts should be reset to 0
        var dbUser = await ctx.Users.FirstAsync(u => u.Email == "resetcount@test.com");
        Assert.Equal(0, dbUser.FailedAttempts);
        Assert.Null(dbUser.LockoutEnd);
    }

    // --- Password Reset Token Tests ---

    [Fact]
    public async Task GeneratePasswordResetToken_KnownEmail_ReturnsToken()
    {
        var ctx = await CreateContextWithUser("reset@test.com", "Admin@123!");
        var service = new AuthService(ctx);

        var token = await service.GeneratePasswordResetTokenAsync("reset@test.com");

        Assert.NotNull(token);
        Assert.True(token.Length > 10);
    }

    [Fact]
    public async Task GeneratePasswordResetToken_UnknownEmail_ReturnsNull()
    {
        var ctx = CreateInMemoryContext();
        var service = new AuthService(ctx);

        var token = await service.GeneratePasswordResetTokenAsync("nobody@test.com");

        Assert.Null(token);
    }
}
