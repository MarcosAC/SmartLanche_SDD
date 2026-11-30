using SmartLanche.Application.DTOs;
using SmartLanche.Domain.Entities;

namespace SmartLanche.Application.Services;

public abstract class BaseService
{
    protected static OrderDto MapToDto(Order order)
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