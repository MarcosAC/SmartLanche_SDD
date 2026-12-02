using SmartLanche.Domain.Enums;

namespace SmartLanche.Domain.Entities;

public class Payment
{
    public int Id { get; set; }

    public int OrderId { get; set; }

    public Order? Order { get; set; }

    public PaymentMethod PaymentMethod { get; set; }

    public decimal AmountPaid { get; set; }

    public decimal Change { get; set; }

    public int Installments { get; set; } = 1;

    public decimal InstallmentAmount => Installments > 0 ? Math.Round(AmountPaid / Installments, 2, MidpointRounding.AwayFromZero) : 0;

    public DateTime DateTime { get; set; } = DateTime.Now;

    public string? Notes { get; set; }

    public bool IsReversed { get; set; }

    public DateTime? ReversedAt { get; set; }

    public string? ReversalReason { get; set; }

    public void Reverse(string reason)
    {
        if (IsReversed)
        {
            throw new InvalidOperationException("O pagamento já foi estornado.");
        }

        IsReversed = true;
        ReversedAt = DateTime.Now;
        ReversalReason = reason;
    }

    public void Validate(decimal orderTotal)
    {
        if (AmountPaid <= 0)
        {
            throw new ArgumentException("O valor pago deve ser maior que zero.", nameof(AmountPaid));
        }

        if (Installments < 1)
        {
            throw new ArgumentException("O número de parcelas deve ser maior ou igual a 1.", nameof(Installments));
        }

        if (Installments > 12)
        {
            throw new ArgumentException("O número de parcelas não pode exceder 12.", nameof(Installments));
        }

        switch (PaymentMethod)
        {
            case PaymentMethod.Cash:
                if (AmountPaid < orderTotal)
                {
                    throw new ArgumentException($"Valor pago (R$ {AmountPaid:N2}) é insuficiente. Total do pedido: R$ {orderTotal:N2}.", nameof(AmountPaid));
                }
                Change = AmountPaid - orderTotal;
                break;

            case PaymentMethod.CreditCard:
            case PaymentMethod.DebitCard:
            case PaymentMethod.Pix:
                if (AmountPaid != orderTotal)
                {
                    throw new ArgumentException($"Para {PaymentMethod}, o valor pago deve ser igual ao total do pedido (R$ {orderTotal:N2}).", nameof(AmountPaid));
                }
                Change = 0;
                break;

            case PaymentMethod.OnAccount:
                // OnAccount uses order total to create pending payment
                // AmountPaid is not used at closing time
                Change = 0;
                break;
        }
    }
}