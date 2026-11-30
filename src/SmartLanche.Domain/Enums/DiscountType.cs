using System.ComponentModel;

namespace SmartLanche.Domain.Enums;

public enum DiscountType
{
    [Description("Percentage")]
    Percentage = 1,

    [Description("Fixed Amount")]
    FixedAmount = 2
}