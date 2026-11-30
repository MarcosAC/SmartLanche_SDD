using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class OrderPromotionService : ScopedServiceBase, IOrderPromotionService
{
    public OrderPromotionService(IServiceScopeFactory scopeFactory)
        : base(scopeFactory)
    {
    }

    public async Task<OrderDto> RecalculateWithPromotionsAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var promotionService = scope.ServiceProvider.GetRequiredService<IPromotionService>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("The specified order does not exist.");
            }

            if (order.Status != OrderStatus.Open && order.Status != OrderStatus.InPreparation)
            {
                throw new InvalidOperationException("Only open or in-preparation orders can be recalculated.");
            }

            var eligiblePromotions = await promotionService.GetEligiblePromotionsAsync(orderId, DateTime.Now, ct);

            foreach (var item in order.OrderItems)
            {
                var applicablePromotions = eligiblePromotions
                    .Where(p => p.IsGlobal ||
                                p.ApplicableProductIds.Contains(item.ProductId) ||
                                (item.Product != null && p.ApplicableCategoryIds.Contains(item.Product.CategoryId)))
                    .OrderByDescending(p => p.Priority)
                    .ThenBy(p => p.Id)
                    .ToList();

                if (applicablePromotions.Count > 0)
                {
                    var promotion = applicablePromotions[0];
                    var discount = promotion.CalculateDiscount(item.Subtotal);
                    item.UnitPrice -= discount / item.Quantity;
                }
            }

            order.RecalculateTotal();

            await orderRepository.UpdateAsync(order, ct);

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PromotionDto>> GetAppliedPromotionsAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var promotionService = scope.ServiceProvider.GetRequiredService<IPromotionService>();

            var order = await orderRepository.GetByIdAsync(orderId, ct);

            if (order is null)
            {
                return [];
            }

            var eligiblePromotions = await promotionService.GetEligiblePromotionsAsync(orderId, DateTime.Now, ct);

            var applied = order.OrderItems
                .SelectMany(item => eligiblePromotions
                    .Where(p => p.IsGlobal ||
                                p.ApplicableProductIds.Contains(item.ProductId) ||
                                (item.Product != null && p.ApplicableCategoryIds.Contains(item.Product.CategoryId)))
                    .OrderByDescending(p => p.Priority)
                    .ThenBy(p => p.Id)
                    .Take(1))
                .DistinctBy(p => p.Id)
                .ToList();

            return applied;
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PromotionDto>> GetEligiblePromotionsAsync(int orderId, DateTime date, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var promotionService = scope.ServiceProvider.GetRequiredService<IPromotionService>();

            return await promotionService.GetEligiblePromotionsAsync(orderId, date, ct);
        }, cancellationToken);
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
                Subtotal = i.Subtotal,
                ComboId = i.ComboId
            }).ToList(),
            Payments = order.Payments.Select(p => new PaymentDto
            {
                Id = p.Id,
                OrderId = p.OrderId,
                CustomerName = p.Order?.Customer?.Name,
                PaymentMethod = p.PaymentMethod,
                AmountPaid = p.AmountPaid,
                Change = p.Change,
                Installments = p.Installments,
                InstallmentAmount = p.InstallmentAmount,
                DateTime = p.DateTime,
                Notes = p.Notes,
                IsReversed = p.IsReversed,
                ReversedAt = p.ReversedAt,
                ReversalReason = p.ReversalReason
            }).ToList()
        };
    }
}