using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.DTOs;

public class RegisterExitRequest
{
    public int InventoryItemId { get; set; }
    public decimal Quantity { get; set; }
    public InventoryMovementReason Reason { get; set; }
    public string? Notes { get; set; }
}