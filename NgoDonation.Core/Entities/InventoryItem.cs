namespace NgoDonation.Core.Entities;

public class InventoryItem
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public int CurrentStock { get; set; }
}
