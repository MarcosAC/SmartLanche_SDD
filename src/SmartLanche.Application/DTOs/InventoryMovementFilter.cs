using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.DTOs;

public class InventoryMovementFilter
{
    public int? ItemId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public InventoryMovementType? Type { get; set; }
    public InventoryMovementReason? Reason { get; set; }
    public int? OrderId { get; set; }
    public int? ComboId { get; set; }
    public string? SearchTerm { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;

    public int Skip => (Page - 1) * PageSize;
    public int Take => PageSize;
}