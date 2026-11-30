using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;
using Xunit;

namespace SmartLanche.Domain.Tests.Entities;

public class PaymentTests
{
    [Fact]
    public void Payment_Cash_WithSufficientAmount_CalculatesChange()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Installments = 1
        };

        payment.Validate(35m);

        Assert.Equal(15m, payment.Change);
        Assert.False(payment.IsReversed);
    }

    [Fact]
    public void Payment_Cash_WithInsufficientAmount_ThrowsException()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 20m,
            Installments = 1
        };

        var ex = Assert.Throws<ArgumentException>(() => payment.Validate(35m));
        Assert.Contains("insufficient", ex.Message);
    }

    [Fact]
    public void Payment_Card_WithExactAmount_Succeeds()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 35m,
            Installments = 1
        };

        payment.Validate(35m);

        Assert.Equal(0, payment.Change);
    }

    [Fact]
    public void Payment_Card_WithDifferentAmount_ThrowsException()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 40m,
            Installments = 1
        };

        var ex = Assert.Throws<ArgumentException>(() => payment.Validate(35m));
        Assert.Contains("equal order total", ex.Message);
    }

    [Fact]
    public void Payment_Pix_WithExactAmount_Succeeds()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.Pix,
            AmountPaid = 35m,
            Installments = 1
        };

        payment.Validate(35m);

        Assert.Equal(0, payment.Change);
    }

    [Fact]
    public void Payment_OnAccount_SetsChangeToZero()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.OnAccount,
            AmountPaid = 35m,
            Installments = 1
        };

        payment.Validate(35m);

        Assert.Equal(0, payment.Change);
    }

    [Fact]
    public void Payment_Installments_CalculatesInstallmentAmountCorrectly()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 120m,
            Installments = 3
        };

        payment.Validate(120m);

        Assert.Equal(40m, payment.InstallmentAmount);
    }

    [Fact]
    public void Payment_Installments_TooMany_ThrowsException()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 120m,
            Installments = 13
        };

        var ex = Assert.Throws<ArgumentException>(() => payment.Validate(120m));
        Assert.Contains("exceed 12", ex.Message);
    }

    [Fact]
    public void Payment_Installments_ZeroOrNegative_ThrowsException()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 120m,
            Installments = 0
        };

        var ex = Assert.Throws<ArgumentException>(() => payment.Validate(120m));
        Assert.Contains("greater than or equal to 1", ex.Message);
    }

    [Fact]
    public void Payment_AmountPaid_ZeroOrNegative_ThrowsException()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 0,
            Installments = 1
        };

        var ex = Assert.Throws<ArgumentException>(() => payment.Validate(35m));
        Assert.Contains("greater than zero", ex.Message);
    }

    [Fact]
    public void Payment_Reverse_Success()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 35m,
            Installments = 1
        };

        payment.Validate(35m);
        payment.Reverse("Cancelled by customer");

        Assert.True(payment.IsReversed);
        Assert.NotNull(payment.ReversedAt);
        Assert.Equal("Cancelled by customer", payment.ReversalReason);
    }

    [Fact]
    public void Payment_Reverse_AlreadyReversed_ThrowsException()
    {
        var payment = new Payment
        {
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 35m,
            Installments = 1
        };

        payment.Validate(35m);
        payment.Reverse("First reversal");

        var ex = Assert.Throws<InvalidOperationException>(() => payment.Reverse("Second reversal"));
        Assert.Contains("already been reversed", ex.Message);
    }
}