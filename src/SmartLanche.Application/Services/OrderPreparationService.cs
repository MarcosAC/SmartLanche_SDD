using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class OrderPreparationService : ScopedServiceBase, IOrderPreparationService
{
    public event EventHandler? OrderChanged;

    public OrderPreparationService(IServiceScopeFactory scopeFactory)
        : base(scopeFactory)
    {
    }

    private void OnOrderChanged()
    {
        OrderChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<IReadOnlyList<OrderPreparationDto>> GetPreparingOrdersAsync(CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var orders = await orderRepository.GetAllAsync(
                status: (int)OrderStatus.InPreparation,
                cancellationToken: ct);

            return orders.Select(MapToPreparationDto).ToList();
        }, cancellationToken);
    }

    public async Task<OrderDto?> MarkAsReadyAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                return null;
            }

            order.MarkAsReady();

            await orderRepository.UpdateAsync(order, ct);

            OnOrderChanged();

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto?> CancelOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                return null;
            }

            order.Cancel();

            await orderRepository.UpdateAsync(order, ct);

            OnOrderChanged();

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto?> StartPreparationAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                return null;
            }

            if (order.Status != OrderStatus.Open)
            {
                return null;
            }

            order.StartPreparation();

            await orderRepository.UpdateAsync(order, ct);

            OnOrderChanged();

            return MapToDto(order);
        }, cancellationToken);
    }

    private static OrderPreparationDto MapToPreparationDto(Order order)
    {
        var elapsedTime = order.PreparationStartedAt.HasValue
            ? DateTime.Now - order.PreparationStartedAt.Value
            : (TimeSpan?)null;

        var itemsSummary = string.Join(", ",
            order.OrderItems
                .GroupBy(i => i.Product?.Name ?? "Product")
                .Select(g => $"{g.Sum(i => i.Quantity)}x {g.Key}"));

        return new OrderPreparationDto
        {
            Id = order.Id,
            OrderDate = order.OrderDate,
            PreparationStartedAt = order.PreparationStartedAt,
            ElapsedTime = elapsedTime,
            CustomerName = order.Customer?.Name,
            TotalAmount = order.TotalAmount,
            ItemsSummary = itemsSummary,
            Status = order.Status
        };
    }

    private static OrderDto MapToDto(Order order)
    {
        return new OrderDto
        {
            Id = order.Id,
            CustomerId = order.CustomerId,
            CustomerName = order.Customer?.Name,
            OrderDate = order.OrderDate,
            Status = order.Status,
            TotalAmount = order.TotalAmount,
            Notes = order.Notes,
            PreparationStartedAt = order.PreparationStartedAt,
            DeliveredAt = order.DeliveredAt,
            CancelledAt = order.CancelledAt,
            Items = order.OrderItems.Select(i => new OrderItemDto
            {
                Id = i.Id,
                OrderId = i.OrderId,
                ProductId = i.ProductId,
                ProductName = i.Product?.Name ?? string.Empty,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                Subtotal = i.Subtotal
            }).ToList()
        };
    }
}