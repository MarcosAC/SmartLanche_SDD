using System.ComponentModel;

namespace SmartLanche.Domain.Enums;

public enum InventoryMovementReason
{
    [Description("Purchase")]
    Purchase = 1,

    [Description("Restocking")]
    Restocking = 2,

    [Description("Sale")]
    Sale = 3,

    [Description("Loss")]
    Loss = 4,

    [Description("Adjustment")]
    Adjustment = 5,

    [Description("Internal Consumption")]
    InternalConsumption = 6,

    [Description("Donation")]
    Donation = 7,

    [Description("Supplier Return")]
    SupplierReturn = 8,

    [Description("Sale Reversal")]
    SaleReversal = 9
}