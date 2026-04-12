namespace NgoDonation.Services.Interfaces;

public interface ISmsService
{
    Task SendAsync(string phoneNumber, string message);
}
