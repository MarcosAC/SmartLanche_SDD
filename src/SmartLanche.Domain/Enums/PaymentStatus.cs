using System.ComponentModel;

namespace SmartLanche.Domain.Enums;

public enum PaymentStatus
{
    [Description("Unpaid")]
    Unpaid = 1,

    [Description("Partial")]
    Partial = 2,

    [Description("Paid")]
    Paid = 3,

    [Description("Cancelled")]
    Cancelled = 4
}