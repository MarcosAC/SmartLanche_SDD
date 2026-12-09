using System.Transactions;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class InventoryService : IInventoryService
{
    private readonly IInventoryRepository _inventoryRepository;
    private readonly IInventoryMovementRepository _movementRepository;

    public InventoryService(
        IInventoryRepository inventoryRepository,
        IInventoryMovementRepository movementRepository)
    {
        _inventoryRepository = inventoryRepository ?? throw new ArgumentNullException(nameof(inventoryRepository));
        _movementRepository = movementRepository ?? throw new ArgumentNullException(nameof(movementRepository));
    }

    private static void ValidateInventoryItemNotExists(InventoryItem? item, string message)
    {
        if (item is not null)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void ValidateInventoryItemExists(InventoryItem? item, int id, string paramName)
    {
        ValidationHelper.ValidateExists(item, "Item de estoque", id);
    }

    public async Task<InventoryItemDto> CreateAsync(CreateInventoryItemRequest request, CancellationToken cancellationToken = default)
    {
        if (request.ProductId.HasValue)
        {
            var existing = await _inventoryRepository.GetByProductIdAsync(request.ProductId.Value, cancellationToken);
            ValidateInventoryItemNotExists(existing, "Já existe um item de estoque para este produto.");
        }

        var item = new InventoryItem
        {
            ProductId = request.ProductId,
            Name = request.Name,
            CurrentQuantity = request.CurrentQuantity,
            MinQuantity = request.MinQuantity,
            TotalReceivedQuantity = request.TotalReceivedQuantity,
            UnitPrice = request.UnitPrice,
            UnitOfMeasure = request.UnitOfMeasure,
            Notes = request.Notes
        };

        item.ValidateForCreate();

        if (item.CurrentQuantity > 0)
        {
            var initialMovement = new InventoryMovement
            {
                InventoryItemId = item.Id,
                Type = InventoryMovementType.Entry,
                Reason = InventoryMovementReason.Purchase,
                Quantity = item.CurrentQuantity,
                UnitPrice = item.UnitPrice,
                DateTime = DateTime.UtcNow,
                Supplier = "Initial stock",
                Notes = "Inventory item creation"
            };
            item.Movements.Add(initialMovement);
        }

        await _inventoryRepository.AddAsync(item, cancellationToken);

        return MapToDto(item);
    }

    public async Task<InventoryItemDto> UpdateAsync(int id, UpdateInventoryItemRequest request, CancellationToken cancellationToken = default)
    {
        var item = await _inventoryRepository.GetByIdAsync(id, cancellationToken);

        ValidateInventoryItemExists(item, id, nameof(id));

        item.MinQuantity = request.MinQuantity;
        item.UnitPrice = request.UnitPrice;
        item.UnitOfMeasure = request.UnitOfMeasure;
        item.Notes = request.Notes;

        item.ValidateForUpdate();

        await _inventoryRepository.UpdateAsync(item, cancellationToken);

        return MapToDto(item);
    }

    public async Task<InventoryMovementDto> RegisterEntryAsync(RegisterEntryRequest request, CancellationToken cancellationToken = default)
    {
        var item = await _inventoryRepository.GetByIdAsync(request.InventoryItemId, cancellationToken);

        ValidateInventoryItemExists(item, request.InventoryItemId, nameof(request.InventoryItemId));

        item.ApplyEntry(request.Quantity, request.UnitPrice, request.Supplier, request.Notes);

        await _inventoryRepository.UpdateAsync(item, cancellationToken);
        await PersistNewMovementsAsync(item, cancellationToken);

        var movement = item.Movements.Last();

        return MapToMovementDto(movement, item.Name);
    }

    public async Task<InventoryMovementDto> RegisterExitAsync(RegisterExitRequest request, CancellationToken cancellationToken = default)
    {
        var item = await _inventoryRepository.GetByIdAsync(request.InventoryItemId, cancellationToken);

        ValidateInventoryItemExists(item, request.InventoryItemId, nameof(request.InventoryItemId));

        item.ApplyExit(request.Quantity, request.Reason, request.Notes);

        await _inventoryRepository.UpdateAsync(item, cancellationToken);
        await PersistNewMovementsAsync(item, cancellationToken);

        var movement = item.Movements.Last();

        return MapToMovementDto(movement, item.Name);
    }

    public async Task<IReadOnlyList<InventoryItemDto>> GetLowStockItemsAsync(CancellationToken cancellationToken = default)
    {
        var items = await _inventoryRepository.GetAllAsync(true, null, cancellationToken);
        return items.Where(i => i.IsLowStock).Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<InventoryItemDto>> GetOutOfStockItemsAsync(CancellationToken cancellationToken = default)
    {
        var items = await _inventoryRepository.GetAllAsync(true, null, cancellationToken);
        return items.Where(i => i.IsOutOfStock).Select(MapToDto).ToList();
    }

    public async Task<decimal> GetTotalInventoryValueAsync(CancellationToken cancellationToken = default)
    {
        return await _inventoryRepository.GetTotalInventoryValueAsync(cancellationToken);
    }

    public async Task AutomaticOrderDeductionAsync(int orderId, IReadOnlyList<OrderItem> orderItems, CancellationToken cancellationToken = default)
    {
        // Use TransactionScope to ensure all inventory deductions are atomic
        // Requires: services.AddDbContext<...>(ServiceLifetime.Scoped) and compatible SQL Server
        using var scope = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);

        foreach (var orderItem in orderItems)
        {
            await ProcessOrderItemAsync(orderItem, orderId, cancellationToken);
        }

        scope.Complete();
    }

    public async Task RevertOrderDeductionAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var movements = await _movementRepository.GetByOrderAsync(orderId, cancellationToken);

        var saleMovements = movements.Where(m => m.Reason == InventoryMovementReason.Sale).ToList();

        foreach (var movement in saleMovements)
        {
            var item = await _inventoryRepository.GetByIdAsync(movement.InventoryItemId, cancellationToken);

            if (item is not null)
            {
                item.CurrentQuantity += movement.Quantity;

                var reversalMovement = new InventoryMovement
                {
                    InventoryItemId = item.Id,
                    Type = InventoryMovementType.Entry,
                    Reason = InventoryMovementReason.SaleReversal,
                    Quantity = movement.Quantity,
                    UnitPrice = movement.UnitPrice,
                    DateTime = DateTime.UtcNow,
                    OrderId = orderId,
                    ComboId = movement.ComboId,
                    Notes = $"Sale reversal - Order #{orderId}"
                };

                item.Movements.Add(reversalMovement);

                await _inventoryRepository.UpdateAsync(item, cancellationToken);
                await PersistNewMovementsAsync(item, cancellationToken);
            }
        }
    }

    private async Task ProcessOrderItemAsync(OrderItem orderItem, int orderId, CancellationToken cancellationToken)
    {
        if (orderItem.ProductId > 0)
        {
            var inventoryItem = await _inventoryRepository.GetByProductIdAsync(orderItem.ProductId, cancellationToken);

            if (inventoryItem is not null)
            {
                var quantity = orderItem.Quantity;

                inventoryItem.CurrentQuantity -= quantity;

                var movement = new InventoryMovement
                {
                    InventoryItemId = inventoryItem.Id,
                    Type = InventoryMovementType.Exit,
                    Reason = InventoryMovementReason.Sale,
                    Quantity = quantity,
                    UnitPrice = inventoryItem.UnitPrice,
                    DateTime = DateTime.UtcNow,
                    OrderId = orderId,
                    ComboId = orderItem.ComboId,
                    Notes = $"Automatic deduction - Order #{orderId}"
                };

                inventoryItem.Movements.Add(movement);

                await _inventoryRepository.UpdateAsync(inventoryItem, cancellationToken);
                await PersistNewMovementsAsync(inventoryItem, cancellationToken);
            }
            // If no inventory item exists for this product, skip creating movement
            // to avoid FK violation (InventoryItemId would be 0)
            // Consider making InventoryItemId nullable in InventoryMovement if logging is needed
        }
    }

    private async Task PersistNewMovementsAsync(InventoryItem item, CancellationToken cancellationToken)
    {
        // Persist only movements that don't have an ID yet (new movements not saved via cascade)
        // This handles both EF Core (where cascade saves them and assigns IDs) and fake repositories (where they need explicit AddAsync)
        var newMovements = item.Movements.Where(m => m.Id == 0).ToList();
        foreach (var movement in newMovements)
        {
            await _movementRepository.AddAsync(movement, cancellationToken);
        }
    }

    private static InventoryItemDto MapToDto(InventoryItem item)
    {
        return new InventoryItemDto
        {
            Id = item.Id,
            ProductId = item.ProductId,
            ProductName = item.Product?.Name,
            Name = item.Name,
            CurrentQuantity = item.CurrentQuantity,
            MinQuantity = item.MinQuantity,
            TotalReceivedQuantity = item.TotalReceivedQuantity,
            UnitPrice = item.UnitPrice,
            UnitOfMeasure = item.UnitOfMeasure,
            Notes = item.Notes,
            IsLowStock = item.IsLowStock,
            IsOutOfStock = item.IsOutOfStock,
            TotalValue = item.TotalValue
        };
    }

    private static InventoryMovementDto MapToMovementDto(InventoryMovement movement, string itemName)
    {
        return new InventoryMovementDto
        {
            Id = movement.Id,
            InventoryItemId = movement.InventoryItemId,
            ItemName = itemName,
            Type = movement.Type,
            Reason = movement.Reason,
            Quantity = movement.Quantity,
            UnitPrice = movement.UnitPrice,
            TotalValue = movement.TotalValue,
            DateTime = movement.DateTime,
            OrderId = movement.OrderId,
            ComboId = movement.ComboId,
            Supplier = movement.Supplier,
            Notes = movement.Notes
        };
    }
}