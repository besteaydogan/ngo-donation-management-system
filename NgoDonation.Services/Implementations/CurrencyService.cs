using Microsoft.Extensions.Logging;
using System.Xml;

namespace NgoDonation.Services.Implementations;

public interface ICurrencyService
{
    Task<decimal> GetExchangeRateAsync(string currencyCode); // "USD" veya "EUR"
    Task<decimal> ConvertToTryAsync(decimal amount, string currencyCode);
}

public class CurrencyService : ICurrencyService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<CurrencyService> _logger;

    // Simple in-memory cache (key: currencyCode, value: (rate, fetchedAt))
    private static readonly Dictionary<string, (decimal Rate, DateTime FetchedAt)> _cache = new();
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(30);

    public CurrencyService(HttpClient httpClient, ILogger<CurrencyService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<decimal> GetExchangeRateAsync(string currencyCode)
    {
        currencyCode = currencyCode.ToUpperInvariant();

        // Return cached rate if fresh
        if (_cache.TryGetValue(currencyCode, out var cached) &&
            DateTime.UtcNow - cached.FetchedAt < CacheDuration)
        {
            return cached.Rate;
        }

        try
        {
            var xml = await _httpClient.GetStringAsync("https://www.tcmb.gov.tr/kurlar/today.xml");
            var doc = new XmlDocument();
            doc.LoadXml(xml);

            var node = doc.SelectSingleNode($"//Currency[@CurrencyCode='{currencyCode}']/ForexBuying");
            if (node != null && decimal.TryParse(node.InnerText, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out decimal rate))
            {
                _cache[currencyCode] = (rate, DateTime.UtcNow);
                return rate;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("TCMB API unreachable: {Msg}. Using fallback rates.", ex.Message);
        }

        // Fallback rates if API is down
        return currencyCode switch
        {
            "USD" => 32.0m,
            "EUR" => 34.5m,
            "GBP" => 40.0m,
            _ => 1.0m
        };
    }

    public async Task<decimal> ConvertToTryAsync(decimal amount, string currencyCode)
    {
        if (currencyCode == "TRY") return amount;
        var rate = await GetExchangeRateAsync(currencyCode);
        return Math.Round(amount * rate, 2);
    }
}
