using System.ComponentModel;

namespace SmartLanche.Domain.Enums;

public enum InventoryMovementType
{
    [Description("Entry")]
    Entry = 1,

    [Description("Exit")]
    Exit = 2
}