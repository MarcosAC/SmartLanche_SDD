using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.DTOs;

public class OrderPreparationDto
{
    public int Id { get; set; }
    public DateTime OrderDate { get; set; }
    public DateTime? PreparationStartedAt { get; set; }
    public TimeSpan? ElapsedTime { get; set; }
    public string? CustomerName { get; set; }
    public decimal TotalAmount { get; set; }
    public string ItemsSummary { get; set; } = string.Empty;
    public OrderStatus Status { get; set; }
}