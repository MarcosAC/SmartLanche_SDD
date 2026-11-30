using SmartLanche.Domain.Enums;

namespace SmartLanche.Domain.Entities;

public class PendingPayment
{
    public int Id { get; set; }

    public int CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public int OrderId { get; set; }

    public Order? Order { get; set; }

    public decimal OriginalAmount { get; set; }

    public decimal AmountPaid { get; set; }

    public decimal PendingBalance => OriginalAmount - AmountPaid;

    public DateTime DateTime { get; set; } = DateTime.Now;

    public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;

    public DateTime? PaymentDate { get; set; }

    public string? Notes { get; set; }

    public ICollection<PendingPaymentHistory> History { get; set; } = new List<PendingPaymentHistory>();

    public void RegisterPayment(decimal amount, PaymentMethod paymentMethod, string? notes = null)
    {
        if (PaymentStatus == PaymentStatus.Paid)
        {
            throw new InvalidOperationException("Pending payment is already paid.");
        }

        if (amount <= 0)
        {
            throw new ArgumentException("Payment amount must be greater than zero.", nameof(amount));
        }

        if (amount > PendingBalance)
        {
            throw new ArgumentException($"Amount (R$ {amount:N2}) exceeds pending balance (R$ {PendingBalance:N2}).", nameof(amount));
        }

        AmountPaid += amount;

        var history = new PendingPaymentHistory
        {
            PendingPaymentId = Id,
            AmountPaid = amount,
            DateTime = DateTime.Now,
            PaymentMethod = paymentMethod,
            Notes = notes
        };

        History.Add(history);

        if (PendingBalance <= 0)
        {
            PaymentStatus = PaymentStatus.Paid;
            PaymentDate = DateTime.Now;
        }
    }

    public void Cancel(string reason)
    {
        if (PaymentStatus == PaymentStatus.Paid)
        {
            throw new InvalidOperationException("Cannot cancel already paid pending payment.");
        }

        PaymentStatus = PaymentStatus.Unpaid;
        Notes = $"CANCELLED: {reason}. {Notes}".Trim();
    }
}

public class PendingPaymentHistory
{
    public int Id { get; set; }

    public int PendingPaymentId { get; set; }

    public PendingPayment? PendingPayment { get; set; }

    public decimal AmountPaid { get; set; }

    public DateTime DateTime { get; set; }

    public PaymentMethod PaymentMethod { get; set; }

    public string? Notes { get; set; }
}