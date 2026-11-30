using SmartLanche.Domain.Enums;

namespace SmartLanche.Domain.Entities;

public class InventoryItem
{
    public int Id { get; set; }

    public int? ProductId { get; set; }

    public Product? Product { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal CurrentQuantity { get; set; }

    public decimal MinQuantity { get; set; }

    public decimal TotalReceivedQuantity { get; set; }

    public decimal UnitPrice { get; set; }

    public string UnitOfMeasure { get; set; } = "UN";

    public string? Notes { get; set; }

    public bool IsLowStock => CurrentQuantity <= MinQuantity && CurrentQuantity > 0;

    public bool IsOutOfStock => CurrentQuantity <= 0;

    public decimal TotalValue => CurrentQuantity * UnitPrice;

    public ICollection<InventoryMovement> Movements { get; set; } = [];

    public void ValidateForCreate()
    {
        if (string.IsNullOrWhiteSpace(Name))
        {
            throw new ArgumentException("Name is required.", nameof(Name));
        }

        if (Name.Length > 150)
        {
            throw new ArgumentException("Name must have at most 150 characters.", nameof(Name));
        }

        if (MinQuantity < 0)
        {
            throw new ArgumentException("Minimum quantity cannot be negative.", nameof(MinQuantity));
        }

        if (UnitPrice < 0)
        {
            throw new ArgumentException("Unit price cannot be negative.", nameof(UnitPrice));
        }

        if (string.IsNullOrWhiteSpace(UnitOfMeasure))
        {
            throw new ArgumentException("Unit of measure is required.", nameof(UnitOfMeasure));
        }

        if (UnitOfMeasure.Length > 20)
        {
            throw new ArgumentException("Unit of measure must have at most 20 characters.", nameof(UnitOfMeasure));
        }

        if (Notes?.Length > 500)
        {
            throw new ArgumentException("Notes must have at most 500 characters.", nameof(Notes));
        }
    }

    public void ValidateForUpdate()
    {
        if (MinQuantity < 0)
        {
            throw new ArgumentException("Minimum quantity cannot be negative.", nameof(MinQuantity));
        }

        if (UnitPrice < 0)
        {
            throw new ArgumentException("Unit price cannot be negative.", nameof(UnitPrice));
        }

        if (string.IsNullOrWhiteSpace(UnitOfMeasure))
        {
            throw new ArgumentException("Unit of measure is required.", nameof(UnitOfMeasure));
        }

        if (UnitOfMeasure.Length > 20)
        {
            throw new ArgumentException("Unit of measure must have at most 20 characters.", nameof(UnitOfMeasure));
        }

        if (Notes?.Length > 500)
        {
            throw new ArgumentException("Notes must have at most 500 characters.", nameof(Notes));
        }
    }

    public void ApplyEntry(decimal quantity, decimal unitPrice, string? supplier, string? notes)
    {
        if (quantity <= 0)
        {
            throw new ArgumentException("Entry quantity must be greater than zero.", nameof(quantity));
        }

        CurrentQuantity += quantity;
        TotalReceivedQuantity += quantity;
        UnitPrice = unitPrice;

        var movement = new InventoryMovement
        {
            InventoryItemId = Id,
            Type = InventoryMovementType.Entry,
            Reason = InventoryMovementReason.Purchase,
            Quantity = quantity,
            UnitPrice = unitPrice,
            DateTime = DateTime.UtcNow,
            Supplier = supplier,
            Notes = notes
        };

        Movements.Add(movement);
    }

    public void ApplyExit(decimal quantity, InventoryMovementReason reason, string? notes)
    {
        if (quantity <= 0)
        {
            throw new ArgumentException("Exit quantity must be greater than zero.", nameof(quantity));
        }

        if (CurrentQuantity < quantity)
        {
            throw new InvalidOperationException($"Insufficient stock. Available: {CurrentQuantity}, Requested: {quantity}");
        }

        CurrentQuantity -= quantity;

        var movement = new InventoryMovement
        {
            InventoryItemId = Id,
            Type = InventoryMovementType.Exit,
            Reason = reason,
            Quantity = quantity,
            UnitPrice = UnitPrice,
            DateTime = DateTime.UtcNow,
            Notes = notes
        };

        Movements.Add(movement);
    }
}