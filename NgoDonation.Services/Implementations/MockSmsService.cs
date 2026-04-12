using Microsoft.Extensions.Logging;
using NgoDonation.Services.Interfaces;

namespace NgoDonation.Services.Implementations;

/// <summary>
/// Mock SMS service — logs messages to the console.
/// Replace with a real provider (e.g. Twilio, NetGSM) by implementing ISmsService.
/// </summary>
public class MockSmsService : ISmsService
{
    private readonly ILogger<MockSmsService> _logger;

    public MockSmsService(ILogger<MockSmsService> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string phoneNumber, string message)
    {
        _logger.LogInformation("[SMS MOCK] To: {Phone} | Message: {Message}", phoneNumber, message);
        Console.WriteLine($"[SMS] → {phoneNumber}: {message}");
        return Task.CompletedTask;
    }
}
