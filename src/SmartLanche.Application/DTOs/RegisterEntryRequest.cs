using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.DTOs;

public class RegisterEntryRequest
{
    public int InventoryItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? Supplier { get; set; }
    public string? Notes { get; set; }
}