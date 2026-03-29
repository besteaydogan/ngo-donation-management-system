using NgoDonation.Core.Entities;

namespace NgoDonation.Web.Models;

public class StockListViewModel
{
    public List<InventoryItem> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string? SearchQuery { get; set; }
    public string? CategoryFilter { get; set; }
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
    public int CriticalCount { get; set; }
}

public class StockAlertViewModel
{
    public List<InventoryItem> CriticalItems { get; set; } = new();
    public int LowStockThreshold { get; set; } = 10;
}
