using SmartLanche.Domain.Enums;

namespace SmartLanche.Domain.Entities;

public class InventoryMovement
{
    public int Id { get; set; }

    public int InventoryItemId { get; set; }

    public InventoryItem InventoryItem { get; set; } = null!;

    public InventoryMovementType Type { get; set; }

    public InventoryMovementReason Reason { get; set; }

    public decimal Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public decimal TotalValue => Quantity * UnitPrice;

    public DateTime DateTime { get; set; }

    public int? OrderId { get; set; }

    public int? ComboId { get; set; }

    public string? Supplier { get; set; }

    public string? Notes { get; set; }
}