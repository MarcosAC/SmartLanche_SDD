using SmartLanche.Application.DTOs;
using SmartLanche.Domain.Entities;

namespace SmartLanche.Application.Interfaces;

public interface IInventoryService
{
    Task<InventoryItemDto> CreateAsync(CreateInventoryItemRequest request, CancellationToken cancellationToken = default);

    Task<InventoryItemDto> UpdateAsync(int id, UpdateInventoryItemRequest request, CancellationToken cancellationToken = default);

    Task<InventoryMovementDto> RegisterEntryAsync(RegisterEntryRequest request, CancellationToken cancellationToken = default);

    Task<InventoryMovementDto> RegisterExitAsync(RegisterExitRequest request, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InventoryItemDto>> GetLowStockItemsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<InventoryItemDto>> GetOutOfStockItemsAsync(CancellationToken cancellationToken = default);

    Task<decimal> GetTotalInventoryValueAsync(CancellationToken cancellationToken = default);

    Task AutomaticOrderDeductionAsync(int orderId, IReadOnlyList<OrderItem> orderItems, CancellationToken cancellationToken = default);

    Task RevertOrderDeductionAsync(int orderId, CancellationToken cancellationToken = default);
}