using SmartLanche.Domain.Enums;

namespace SmartLanche.Domain.Entities;

public class Order
{
    public int Id { get; set; }

    public int? CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public DateTime OrderDate { get; set; }

    public OrderStatus Status { get; set; }

    public decimal TotalAmount { get; set; }

    public string? Notes { get; set; }

    public DateTime? PreparationStartedAt { get; set; }

    public DateTime? DeliveredAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public PendingPayment? PendingPayment { get; set; }

    public void RecalculateTotal()
    {
        TotalAmount = OrderItems.Sum(i => i.Subtotal);
    }

    public void ValidateStatusTransition(OrderStatus newStatus)
    {
        if (Status == OrderStatus.Cancelled)
        {
            throw new InvalidOperationException("Cancelled orders cannot have their status changed.");
        }

        var validTransitions = new Dictionary<OrderStatus, OrderStatus[]>
        {
            [OrderStatus.Open] = [OrderStatus.InPreparation, OrderStatus.Cancelled],
            [OrderStatus.InPreparation] = [OrderStatus.Ready, OrderStatus.Completed, OrderStatus.Cancelled],
            [OrderStatus.Ready] = [OrderStatus.Completed, OrderStatus.Cancelled],
            [OrderStatus.Completed] = [],
            [OrderStatus.Cancelled] = [],
        };

        if (!validTransitions.TryGetValue(Status, out var allowed) || !allowed.Contains(newStatus))
        {
            throw new InvalidOperationException($"Invalid status transition: {Status} → {newStatus}");
        }
    }

    public void StartPreparation()
    {
        ValidateStatusTransition(OrderStatus.InPreparation);
        Status = OrderStatus.InPreparation;
        PreparationStartedAt = DateTime.Now;
    }

    public void MarkAsReady()
    {
        ValidateStatusTransition(OrderStatus.Ready);
        Status = OrderStatus.Ready;
    }

    public void Finalize()
    {
        ValidateStatusTransition(OrderStatus.Completed);
        if (!OrderItems.Any())
        {
            throw new InvalidOperationException("Order cannot be completed without items.");
        }
        Status = OrderStatus.Completed;
    }

    public void Cancel()
    {
        ValidateStatusTransition(OrderStatus.Cancelled);
        Status = OrderStatus.Cancelled;
        CancelledAt = DateTime.Now;
    }
}