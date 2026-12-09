using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;
using Xunit;

namespace SmartLanche.Domain.Tests.Entities;

public class PendingPaymentTests
{
    [Fact]
    public void PendingPayment_PendingBalance_CalculatesCorrectly()
    {
        var pending = new PendingPayment
        {
            OriginalAmount = 100m,
            AmountPaid = 30m
        };

        Assert.Equal(70m, pending.PendingBalance);
    }

    [Fact]
    public void PendingPayment_RegisterPayment_PartialPayment_UpdatesBalanceAndStatus()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 0m,
            PaymentStatus = PaymentStatus.Unpaid
        };

        pending.RegisterPayment(30m, PaymentMethod.Cash, "Partial payment");

        Assert.Equal(30m, pending.AmountPaid);
        Assert.Equal(70m, pending.PendingBalance);
        Assert.Equal(PaymentStatus.Unpaid, pending.PaymentStatus);
        Assert.Null(pending.PaymentDate);
        Assert.Single(pending.History);
        Assert.Equal(30m, pending.History.First().AmountPaid);
        Assert.Equal(PaymentMethod.Cash, pending.History.First().PaymentMethod);
        Assert.Equal("Partial payment", pending.History.First().Notes);
    }

    [Fact]
    public void PendingPayment_RegisterPayment_FullPayment_SetsStatusToPaid()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 0m,
            PaymentStatus = PaymentStatus.Unpaid
        };

        pending.RegisterPayment(30m, PaymentMethod.Cash, "Part 1");
        pending.RegisterPayment(70m, PaymentMethod.Pix, "Full payment");

        Assert.Equal(100m, pending.AmountPaid);
        Assert.Equal(0m, pending.PendingBalance);
        Assert.Equal(PaymentStatus.Paid, pending.PaymentStatus);
        Assert.NotNull(pending.PaymentDate);
        Assert.Equal(2, pending.History.Count);
    }

    [Fact]
    public void PendingPayment_RegisterPayment_MultiplePayments_AccumulatesCorrectly()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 0m,
            PaymentStatus = PaymentStatus.Unpaid
        };

        pending.RegisterPayment(25m, PaymentMethod.Cash, "Part 1");
        pending.RegisterPayment(25m, PaymentMethod.CreditCard, "Part 2");
        pending.RegisterPayment(50m, PaymentMethod.Pix, "Part 3");

        Assert.Equal(100m, pending.AmountPaid);
        Assert.Equal(0m, pending.PendingBalance);
        Assert.Equal(PaymentStatus.Paid, pending.PaymentStatus);
        Assert.Equal(3, pending.History.Count);
    }

    [Fact]
    public void PendingPayment_RegisterPayment_ExceedsBalance_ThrowsException()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 80m,
            PaymentStatus = PaymentStatus.Unpaid
        };

        var ex = Assert.Throws<ArgumentException>(() => pending.RegisterPayment(30m, PaymentMethod.Cash));
        Assert.Contains("excede o saldo pendente", ex.Message);
    }

    [Fact]
    public void PendingPayment_RegisterPayment_ZeroValue_ThrowsException()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 0m,
            PaymentStatus = PaymentStatus.Unpaid
        };

        var ex = Assert.Throws<ArgumentException>(() => pending.RegisterPayment(0m, PaymentMethod.Cash));
        Assert.Contains("maior que zero", ex.Message);
    }

    [Fact]
    public void PendingPayment_RegisterPayment_NegativeValue_ThrowsException()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 0m,
            PaymentStatus = PaymentStatus.Unpaid
        };

        var ex = Assert.Throws<ArgumentException>(() => pending.RegisterPayment(-10m, PaymentMethod.Cash));
        Assert.Contains("maior que zero", ex.Message);
    }

    [Fact]
    public void PendingPayment_RegisterPayment_AlreadyPaid_ThrowsException()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 100m,
            PaymentStatus = PaymentStatus.Paid,
            PaymentDate = DateTime.Now
        };

        var ex = Assert.Throws<InvalidOperationException>(() => pending.RegisterPayment(10m, PaymentMethod.Cash));
        Assert.Contains("já foi pago", ex.Message);
    }

    [Fact]
    public void PendingPayment_Cancel_NotPaid_SetsStatusToUnpaid()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 30m,
            PaymentStatus = PaymentStatus.Unpaid,
            Notes = "Original"
        };

        pending.Cancel("Customer gave up");

        Assert.Equal(PaymentStatus.Unpaid, pending.PaymentStatus);
        Assert.Contains("CANCELADO: Customer gave up", pending.Notes);
        Assert.Contains("Original", pending.Notes);
    }

    [Fact]
    public void PendingPayment_Cancel_AlreadyPaid_ThrowsException()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 100m,
            PaymentStatus = PaymentStatus.Paid,
            PaymentDate = DateTime.Now
        };

        var ex = Assert.Throws<InvalidOperationException>(() => pending.Cancel("Attempt to cancel"));
        Assert.Contains("Não é possível cancelar", ex.Message);
    }

    [Fact]
    public void PendingPayment_Cancel_WhenPartiallyPaid_ResetsToNotPaid()
    {
        var pending = new PendingPayment
        {
            Id = 1,
            OriginalAmount = 100m,
            AmountPaid = 50m,
            PaymentStatus = PaymentStatus.Unpaid
        };

        pending.Cancel("Agreement cancelled");

        Assert.Equal(PaymentStatus.Unpaid, pending.PaymentStatus);
        Assert.Contains("Agreement cancelled", pending.Notes);
    }
}