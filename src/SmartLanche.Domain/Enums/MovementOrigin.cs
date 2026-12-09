using System.ComponentModel;

namespace SmartLanche.Domain.Enums;

public enum MovementOrigin
{
    [Description("Manual")]
    Manual = 1,

    [Description("Order")]
    Order = 2,

    [Description("Adjustment")]
    Adjustment = 3
}