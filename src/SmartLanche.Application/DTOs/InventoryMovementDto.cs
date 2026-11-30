using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.DTOs;

public class InventoryMovementDto
{
    public int Id { get; set; }
    public int InventoryItemId { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public InventoryMovementType Type { get; set; }
    public InventoryMovementReason Reason { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalValue { get; set; }
    public DateTime DateTime { get; set; }
    public int? OrderId { get; set; }
    public int? ComboId { get; set; }
    public string? Supplier { get; set; }
    public string? Notes { get; set; }

    // XAML-friendly property aliases (for backward compatibility with existing bindings)
    public DateTime CreatedAt => DateTime;
    public InventoryMovementType Tipo => Type;
    public string Origin => Reason.ToString();
    public decimal Quantidade => Quantity;
    public decimal PreviousQuantity => 0;
    public decimal NewQuantity => 0;
    public string ReasonDescription => Notes ?? Reason.ToString();
    public string ReferenceId => OrderId.HasValue ? $"Order #{OrderId}" : (ComboId.HasValue ? $"Combo #{ComboId}" : (Supplier ?? string.Empty));
}