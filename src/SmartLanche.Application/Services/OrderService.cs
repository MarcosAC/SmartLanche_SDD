using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class OrderService : ScopedServiceBase, IOrderService
{
    public OrderService(IServiceScopeFactory scopeFactory)
        : base(scopeFactory)
    {
    }

    public async Task<IReadOnlyList<ProductSalesDto>> GetTopProductsAsync(int topCount = 5, int days = 7, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var orders = await orderRepository.GetAllAsync(
                null, null, DateTime.Now.AddDays(-days), null, null, null, true, false, ct);

            var productSales = orders
                .Where(o => o.Status == OrderStatus.Completed)
                .SelectMany(o => o.OrderItems)
                .GroupBy(i => i.Product.Name)
                .Select(g => new ProductSalesDto
                {
                    ProductName = g.Key,
                    QuantitySold = g.Sum(i => i.Quantity)
                })
                .OrderByDescending(p => p.QuantitySold)
                .Take(topCount)
                .ToList();

            return productSales;
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<OrderDto>> GetAllAsync(OrderFilterRequest? filter = null, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var orders = await orderRepository.GetAllAsync(
                filter?.Status,
                filter?.CustomerId,
                filter?.DateFrom,
                filter?.DateTo,
                filter?.SearchTerm,
                filter?.SortBy,
                filter?.SortDescending ?? true,
                filter?.ExcludeCancelled ?? true,
                ct);

            return orders.Select(MapToDto).ToList();
        }, cancellationToken);
    }

    public async Task<OrderDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdAsync(id, ct);

            return order is null ? null : MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> CreateAsync(CreateOrderRequest request, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var customerRepository = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();

            if (request.CustomerId.HasValue)
            {
                var customer = await customerRepository.GetByIdAsync(request.CustomerId.Value, ct);

                if (customer is null)
                {
                    throw new InvalidOperationException("O cliente especificado não existe.");
                }

                if (!customer.IsActive)
                {
                    throw new InvalidOperationException("Cliente inativo não pode realizar pedidos.");
                }
            }

            var order = new Order
            {
                CustomerId = request.CustomerId,
                OrderDate = DateTime.Now,
                Status = OrderStatus.Open,
                TotalAmount = 0,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
            };

            await orderRepository.AddAsync(order, ct);

            // Load customer navigation property for DTO mapping
            if (order.CustomerId.HasValue)
            {
                order.Customer = await customerRepository.GetByIdAsync(order.CustomerId.Value, ct);
            }

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> AddItemAsync(AddOrderItemRequest request, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var productRepository = scope.ServiceProvider.GetRequiredService<IProductRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(request.OrderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            if (order.Status != OrderStatus.Open && order.Status != OrderStatus.InPreparation)
            {
                throw new InvalidOperationException("Apenas pedidos abertos ou em preparação podem ser modificados.");
            }

            var product = await productRepository.GetByIdAsync(request.ProductId, ct);

            if (product is null)
            {
                throw new InvalidOperationException("O produto especificado não existe.");
            }

            if (!product.IsActive)
            {
                throw new InvalidOperationException("Não é possível adicionar produto inativo ao pedido.");
            }

            if (request.Quantity <= 0)
            {
                throw new ArgumentException("A quantidade deve ser maior que zero.", nameof(request.Quantity));
            }

            // Merge with existing item if same product (and same combo, if applicable)
            var existingItem = order.OrderItems
                .FirstOrDefault(i => i.ProductId == request.ProductId && i.ComboId == request.ComboId);

            if (existingItem is not null)
            {
                existingItem.Quantity += request.Quantity;
                existingItem.Validate();
            }
            else
            {
                var orderItem = new OrderItem
                {
                    OrderId = request.OrderId,
                    ProductId = request.ProductId,
                    Quantity = request.Quantity,
                    UnitPrice = product.Price,
                    ComboId = request.ComboId
                };

                orderItem.Validate();
                order.OrderItems.Add(orderItem);
            }

            order.RecalculateTotal();

            await orderRepository.UpdateAsync(order, ct);

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> RemoveItemAsync(int orderId, int orderItemId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            if (order.Status != OrderStatus.Open && order.Status != OrderStatus.InPreparation)
            {
                throw new InvalidOperationException("Apenas pedidos abertos ou em preparação podem ser modificados.");
            }

            var item = order.OrderItems.FirstOrDefault(i => i.Id == orderItemId);

            if (item is null)
            {
                throw new InvalidOperationException("Item não encontrado no pedido.");
            }

            order.OrderItems.Remove(item);
            order.RecalculateTotal();

            await orderRepository.UpdateAsync(order, ct);

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> UpdateItemQuantityAsync(UpdateOrderItemRequest request, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(request.OrderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            if (order.Status != OrderStatus.Open && order.Status != OrderStatus.InPreparation)
            {
                throw new InvalidOperationException("Apenas pedidos abertos ou em preparação podem ser modificados.");
            }

            var item = order.OrderItems.FirstOrDefault(i => i.Id == request.OrderItemId);

            if (item is null)
            {
                throw new InvalidOperationException("Item não encontrado no pedido.");
            }

            if (request.Quantity <= 0)
            {
                throw new ArgumentException("A quantidade deve ser maior que zero.", nameof(request.Quantity));
            }

            item.Quantity = request.Quantity;
            item.Validate();

            order.RecalculateTotal();

            await orderRepository.UpdateAsync(order, ct);

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> CloseAsync(CloseOrderRequest request, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var customerRepository = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();
            var paymentService = scope.ServiceProvider.GetRequiredService<IPaymentService>();
            var pendingPaymentService = scope.ServiceProvider.GetRequiredService<IPendingPaymentService>();
            var inventoryService = scope.ServiceProvider.GetRequiredService<IInventoryService>();

            var order = await orderRepository.GetByIdTrackedAsync(request.OrderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            // Allow closing both InPreparation and Ready orders when payment is provided
            var hasPaymentInfo = request.PaymentMethod.HasValue;
            var validStatusForClose = hasPaymentInfo
                ? (order.Status == OrderStatus.InPreparation || order.Status == OrderStatus.Ready)
                : order.Status == OrderStatus.Ready;

            if (!validStatusForClose)
            {
                throw new InvalidOperationException(hasPaymentInfo
                    ? "Apenas pedidos em preparação ou prontos podem ser fechados com pagamento."
                    : "Apenas pedidos prontos podem ser finalizados.");
            }

            if (!order.OrderItems.Any())
            {
                throw new InvalidOperationException("O pedido não pode ser fechado sem itens.");
            }

            // Process payment if payment info is provided
            if (hasPaymentInfo)
            {
                var paymentRequest = new ProcessPaymentRequest
                {
                    OrderId = request.OrderId,
                    PaymentMethod = request.PaymentMethod.Value,
                    AmountPaid = request.AmountPaid ?? 0,
                    Installments = request.Installments ?? 1,
                    Notes = request.Notes
                };

                var paymentResult = await paymentService.ProcessPaymentAsync(paymentRequest, ct);

                if (!paymentResult.Success)
                {
                    throw new InvalidOperationException(paymentResult.ErrorMessage);
                }

                // If payment is OnAccount, validate credit limit before closing
                if (request.PaymentMethod == PaymentMethod.OnAccount && request.CustomerId.HasValue)
                {
                    var customer = await customerRepository.GetByIdAsync(request.CustomerId.Value, ct);
                    if (customer is not null)
                    {
                        var saldoDevedor = await pendingPaymentService.GetOutstandingBalanceAsync(request.CustomerId.Value, ct);
                        var novoSaldo = saldoDevedor + order.TotalAmount;

                        if (customer.CreditLimit > 0 && novoSaldo > customer.CreditLimit)
                        {
                            throw new InvalidOperationException(
                                $"Limite de crédito excedido. Saldo atual: {saldoDevedor:N2}, Novo pedido: {order.TotalAmount:N2}, Limite: {customer.CreditLimit:N2}.");
                        }

                        if (!customer.IsActive)
                        {
                            throw new InvalidOperationException("Cliente inativo não pode realizar pedidos a prazo.");
                        }
                    }
                }
            }

            order.Finalize();

            await orderRepository.UpdateAsync(order, ct);

            // Trigger automatic stock deduction
            await inventoryService.AutomaticOrderDeductionAsync(order.Id, order.OrderItems.ToList(), ct);

            // If payment is OnAccount, create a pending payment
            if (hasPaymentInfo && request.PaymentMethod == PaymentMethod.OnAccount && request.CustomerId.HasValue)
            {
                await pendingPaymentService.CreateForOrderAsync(
                    request.OrderId,
                    request.CustomerId.Value,
                    order.TotalAmount,
                    request.Notes,
                    ct);
            }

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> CancelAsync(CancelOrderRequest request, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var inventoryService = scope.ServiceProvider.GetRequiredService<IInventoryService>();

            var order = await orderRepository.GetByIdTrackedAsync(request.OrderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            if (order.Status == OrderStatus.Cancelled)
            {
                throw new InvalidOperationException("O pedido já foi cancelado.");
            }

            // For all non-Cancelled statuses, mark as Cancelled and keep in database
            var wasDelivered = order.Status == OrderStatus.Completed || order.Status == OrderStatus.Ready;

            order.Cancel();

            await orderRepository.UpdateAsync(order, ct);

            // If order was delivered/ready, restore stock
            if (wasDelivered)
            {
                await inventoryService.RevertOrderDeductionAsync(order.Id, ct);
            }

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task DeleteAsync(int orderId, CancellationToken cancellationToken = default)
    {
        await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            await orderRepository.DeleteAsync(order, ct);
        }, cancellationToken);
    }

    public async Task<OrderDto> MarkAsReadyAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            if (order.Status != OrderStatus.InPreparation)
            {
                throw new InvalidOperationException("Apenas pedidos em preparação podem ser marcados como prontos.");
            }

            order.MarkAsReady();

            await orderRepository.UpdateAsync(order, ct);

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> FinalizeAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var inventoryService = scope.ServiceProvider.GetRequiredService<IInventoryService>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            if (order.Status != OrderStatus.Ready)
            {
                throw new InvalidOperationException("Apenas pedidos prontos podem ser finalizados.");
            }

            if (!order.OrderItems.Any())
            {
                throw new InvalidOperationException("O pedido não pode ser finalizado sem itens.");
            }

            order.Finalize();

            await orderRepository.UpdateAsync(order, ct);

            // Trigger automatic stock deduction
            await inventoryService.AutomaticOrderDeductionAsync(order.Id, order.OrderItems.ToList(), ct);

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> StartPreparationAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdTrackedAsync(orderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            if (order.Status != OrderStatus.Open)
            {
                throw new InvalidOperationException("Apenas pedidos abertos podem iniciar preparação.");
            }

            order.StartPreparation();

            await orderRepository.UpdateAsync(order, ct);

            return MapToDto(order);
        }, cancellationToken);
    }

    public async Task<OrderDto> RecalculateWithPromotionsAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderPromotionService = scope.ServiceProvider.GetRequiredService<IOrderPromotionService>();

            return await orderPromotionService.RecalculateWithPromotionsAsync(orderId, ct);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PromotionDto>> GetAppliedPromotionsAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var orderPromotionService = scope.ServiceProvider.GetRequiredService<IOrderPromotionService>();

            return await orderPromotionService.GetAppliedPromotionsAsync(orderId, ct);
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