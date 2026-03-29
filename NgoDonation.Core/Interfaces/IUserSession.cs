namespace NgoDonation.Core.Interfaces;

public interface IUserSession
{
    int? GetCurrentUserId();
    string? GetIpAddress();
}
