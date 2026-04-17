using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;
using NgoDonation.Services.Implementations;
using System.Security.Cryptography;
using System.Text;

namespace NgoDonation.Web.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "SystemAdmin,Volunteer")]
public class ManagementApiController : ControllerBase
{
    private readonly AppDbContext _context;

    public ManagementApiController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers()
    {
        var users = await _context.Users
            .Include(u => u.Role)
            .Select(u => new
            {
                u.UserId,
                u.FullName,
                u.Email,
                Role = u.Role.RoleName
            })
            .ToListAsync();

        return Ok(users);
    }

    [HttpPost("users")]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Email))
            return BadRequest("Full name and email required.");

        if (string.IsNullOrWhiteSpace(request.Password) || !AuthService.IsPasswordStrong(request.Password))
            return BadRequest("Password must be at least 8 characters and include uppercase, lowercase, number, and special character.");

        if (await _context.Users.AnyAsync(u => u.Email == request.Email))
            return BadRequest($"Email '{request.Email}' already in use.");

        var hash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(request.Password)));

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = request.Email.Trim().ToLower(),
            PasswordHash = hash,
            RoleId = request.RoleId > 0 ? request.RoleId : 2
        };

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        return Ok(new { success = true, userId = user.UserId });
    }

    [HttpDelete("users/{id}")]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await _context.Users.FindAsync(id);
        if (user == null) return NotFound("User not found.");

        _context.Users.Remove(user);
        await _context.SaveChangesAsync();
        return Ok(new { success = true });
    }

    [HttpGet("settings")]
    public async Task<IActionResult> GetSettings()
    {
        var settings = await _context.SystemSettings.ToListAsync();
        return Ok(settings);
    }

    [HttpPut("settings")]
    public async Task<IActionResult> UpdateSetting([FromBody] UpdateSettingRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.KeyName)) return BadRequest();

        var setting = await _context.SystemSettings.FirstOrDefaultAsync(s => s.KeyName == request.KeyName);
        if (setting == null) return NotFound("Setting not found.");

        setting.KeyValue = request.KeyValue;
        await _context.SaveChangesAsync();

        return Ok(new { success = true });
    }
}

public class CreateUserRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public int RoleId { get; set; }
}

public class UpdateSettingRequest
{
    public string KeyName { get; set; } = string.Empty;
    public string KeyValue { get; set; } = string.Empty;
}
