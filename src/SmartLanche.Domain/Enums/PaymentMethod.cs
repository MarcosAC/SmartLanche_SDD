using System.ComponentModel;

namespace SmartLanche.Domain.Enums;

public enum PaymentMethod
{
    [Description("Cash")]
    Cash = 1,

    [Description("Credit Card")]
    CreditCard = 2,

    [Description("Debit Card")]
    DebitCard = 3,

    [Description("Pix")]
    Pix = 4,

    [Description("On Account")]
    OnAccount = 5
}