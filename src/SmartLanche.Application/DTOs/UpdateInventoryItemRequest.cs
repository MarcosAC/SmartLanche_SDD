namespace SmartLanche.Application.DTOs;

public class UpdateInventoryItemRequest
{
    public decimal MinQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string UnitOfMeasure { get; set; } = string.Empty;
    public string? Notes { get; set; }
}