namespace SmartLanche.Application.DTOs;

public class InventoryMovementSummaryDto
{
    public int TotalEntries { get; set; }
    public int TotalExits { get; set; }
    public int NetQuantity { get; set; }
    public decimal TotalEntryValue { get; set; }
    public decimal TotalExitValue { get; set; }
}