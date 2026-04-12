using Microsoft.Extensions.Logging;
using NgoDonation.Services.Interfaces;

namespace NgoDonation.Services.Implementations;

/// <summary>
/// Mock email service — logs messages to the console.
/// Replace with MailKit/SMTP or SendGrid by implementing IEmailService.
/// </summary>
public class MockEmailService : IEmailService
{
    private readonly ILogger<MockEmailService> _logger;

    public MockEmailService(ILogger<MockEmailService> logger)
    {
        _logger = logger;
    }

    public Task SendAsync(string toEmail, string subject, string body)
    {
        _logger.LogInformation("[EMAIL MOCK] To: {Email} | Subject: {Subject}", toEmail, subject);
        Console.WriteLine($"[EMAIL] → {toEmail}");
        Console.WriteLine($"  Subject : {subject}");
        Console.WriteLine($"  Body    : {body}");
        return Task.CompletedTask;
    }
}
