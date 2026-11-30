using System.ComponentModel;

namespace SmartLanche.Domain.Enums;

public enum StockStatus
{
    [Description("Normal")]
    Normal = 0,

    [Description("Low")]
    Low = 1,

    [Description("Out of Stock")]
    OutOfStock = 2
}