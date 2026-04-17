using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NgoDonation.Core.Entities;
using NgoDonation.Data;

namespace NgoDonation.Web.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "SystemAdmin,Volunteer,Auditor")]
public class StockApiController : ControllerBase
{
    private readonly AppDbContext _context;

    public StockApiController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetInventory()
    {
        var items = await _context.Inventory.ToListAsync();
        return Ok(items);
    }

    [HttpPost]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> CreateItem([FromBody] CreateStockItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.ItemName)) return BadRequest("Item name is required.");

        if (await _context.Inventory.AnyAsync(i => i.ItemName == request.ItemName.Trim()))
            return BadRequest($"An item named '{request.ItemName.Trim()}' already exists.");

        var item = new InventoryItem
        {
            ItemName = request.ItemName.Trim(),
            CurrentStock = Math.Max(0, request.InitialStock)
        };

        _context.Inventory.Add(item);
        await _context.SaveChangesAsync();

        return Ok(new { success = true, itemId = item.ItemId });
    }

    [HttpPut("{id}/quantity")]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> UpdateQuantity(int id, [FromBody] UpdateStockQuantityRequest request)
    {
        var item = await _context.Inventory.FindAsync(id);
        if (item == null) return NotFound("Item not found.");

        item.CurrentStock = Math.Max(0, request.Quantity);
        await _context.SaveChangesAsync();

        return Ok(new { success = true, newStock = item.CurrentStock });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "SystemAdmin,Volunteer")]
    public async Task<IActionResult> DeleteItem(int id)
    {
        var item = await _context.Inventory.FindAsync(id);
        if (item == null) return NotFound();

        _context.Inventory.Remove(item);
        await _context.SaveChangesAsync();
        
        return Ok(new { success = true });
    }
}

public class CreateStockItemRequest
{
    public string ItemName { get; set; } = string.Empty;
    public int InitialStock { get; set; }
}

public class UpdateStockQuantityRequest
{
    public int Quantity { get; set; }
}
