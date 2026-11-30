using System.ComponentModel;

namespace SmartLanche.Domain.Enums;

public enum OrderStatus
{
    [Description("Open")]
    Open = 1,

    [Description("In Preparation")]
    InPreparation = 2,

    [Description("Ready")]
    Ready = 3,

    [Description("Completed")]
    Completed = 4,

    [Description("Cancelled")]
    Cancelled = 5
}