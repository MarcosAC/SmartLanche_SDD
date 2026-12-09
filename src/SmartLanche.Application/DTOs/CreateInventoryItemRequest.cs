namespace SmartLanche.Application.DTOs;

public class CreateInventoryItemRequest
{
    public int? ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal CurrentQuantity { get; set; }
    public decimal MinQuantity { get; set; }
    public decimal TotalReceivedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string UnitOfMeasure { get; set; } = string.Empty;
    public string? Notes { get; set; }
}