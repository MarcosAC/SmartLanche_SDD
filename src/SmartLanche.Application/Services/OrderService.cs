using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class OrderService : BaseService, IOrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly ICustomerRepository _customerRepository;
    private readonly IProductRepository _productRepository;
    private readonly IInventoryService _inventoryService;
    private readonly IOrderPromotionService _orderPromotionService;
    private readonly IPaymentService _paymentService;
    private readonly IPendingPaymentService _pendingPaymentService;

    public OrderService(
        IOrderRepository orderRepository,
        ICustomerRepository customerRepository,
        IProductRepository productRepository,
        IInventoryService inventoryService,
        IOrderPromotionService orderPromotionService,
        IPaymentService paymentService,
        IPendingPaymentService pendingPaymentService)
    {
        _orderRepository = orderRepository;
        _customerRepository = customerRepository;
        _productRepository = productRepository;
        _inventoryService = inventoryService;
        _orderPromotionService = orderPromotionService;
        _paymentService = paymentService;
        _pendingPaymentService = pendingPaymentService;
    }

    public async Task<IReadOnlyList<ProductSalesDto>> GetTopProductsAsync(int topCount = 5, int days = 7, CancellationToken cancellationToken = default)
    {
        var orders = await _orderRepository.GetAllAsync(null, null, DateTime.Now.AddDays(-days), null, null, null, true, false, cancellationToken);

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
    }

    public async Task<IReadOnlyList<OrderDto>> GetAllAsync(OrderFilterRequest? filter = null, CancellationToken cancellationToken = default)
    {
        var orders = await _orderRepository.GetAllAsync(
            filter?.Status,
            filter?.CustomerId,
            filter?.DateFrom,
            filter?.DateTo,
            filter?.SearchTerm,
            filter?.SortBy,
            filter?.SortDescending ?? true,
            filter?.ExcludeCancelled ?? true,
            cancellationToken);

        return orders.Select(MapToDto).ToList();
    }

    public async Task<OrderDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdAsync(id, cancellationToken);

        return order is null ? null : MapToDto(order);
    }

    public async Task<OrderDto> CreateAsync(CreateOrderRequest request, CancellationToken cancellationToken = default)
    {
        if (request.CustomerId.HasValue)
        {
            var customer = await _customerRepository.GetByIdAsync(request.CustomerId.Value, cancellationToken);

            if (customer is null)
            {
                throw new InvalidOperationException("The specified customer does not exist.");
            }

            if (!customer.IsActive)
            {
                throw new InvalidOperationException("Inactive customer cannot place orders.");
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

        await _orderRepository.AddAsync(order, cancellationToken);

        return MapToDto(order);
    }

    public async Task<OrderDto> AddItemAsync(AddOrderItemRequest request, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(request.OrderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        if (order.Status != OrderStatus.Open && order.Status != OrderStatus.InPreparation)
        {
            throw new InvalidOperationException("Only open or in-preparation orders can be modified.");
        }

        var product = await _productRepository.GetByIdAsync(request.ProductId, cancellationToken);

        if (product is null)
        {
            throw new InvalidOperationException("The specified product does not exist.");
        }

        if (!product.IsActive)
        {
            throw new InvalidOperationException("Cannot add inactive product to order.");
        }

        if (request.Quantity <= 0)
        {
            throw new ArgumentException("Quantity must be greater than zero.", nameof(request.Quantity));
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

        await _orderRepository.UpdateAsync(order, cancellationToken);

        return MapToDto(order);
    }

    public async Task<OrderDto> RemoveItemAsync(int orderId, int orderItemId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(orderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        if (order.Status != OrderStatus.Open && order.Status != OrderStatus.InPreparation)
        {
            throw new InvalidOperationException("Only open or in-preparation orders can be modified.");
        }

        var item = order.OrderItems.FirstOrDefault(i => i.Id == orderItemId);

        if (item is null)
        {
            throw new InvalidOperationException("Item not found in order.");
        }

        order.OrderItems.Remove(item);
        order.RecalculateTotal();

        await _orderRepository.UpdateAsync(order, cancellationToken);

        return MapToDto(order);
    }

    public async Task<OrderDto> UpdateItemQuantityAsync(UpdateOrderItemRequest request, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(request.OrderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        if (order.Status != OrderStatus.Open && order.Status != OrderStatus.InPreparation)
        {
            throw new InvalidOperationException("Only open or in-preparation orders can be modified.");
        }

        var item = order.OrderItems.FirstOrDefault(i => i.Id == request.OrderItemId);

        if (item is null)
        {
            throw new InvalidOperationException("Item not found in order.");
        }

        if (request.Quantity <= 0)
        {
            throw new ArgumentException("Quantity must be greater than zero.", nameof(request.Quantity));
        }

        item.Quantity = request.Quantity;
        item.Validate();

        order.RecalculateTotal();

        await _orderRepository.UpdateAsync(order, cancellationToken);

        return MapToDto(order);
    }

    public async Task<OrderDto> CloseAsync(CloseOrderRequest request, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(request.OrderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        // Allow closing both EmPreparacao and Pronto orders when payment is provided
        var hasPaymentInfo = request.PaymentMethod.HasValue;
        var validStatusForClose = hasPaymentInfo
            ? (order.Status == OrderStatus.InPreparation || order.Status == OrderStatus.Ready)
            : order.Status == OrderStatus.Ready;

        if (!validStatusForClose)
        {
            throw new InvalidOperationException(hasPaymentInfo
                ? "Only orders in preparation or ready can be closed with payment."
                : "Only ready orders can be finalized.");
        }

        if (!order.OrderItems.Any())
        {
            throw new InvalidOperationException("Order cannot be closed without items.");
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

            var paymentResult = await _paymentService.ProcessPaymentAsync(paymentRequest, cancellationToken);

            if (!paymentResult.Success)
            {
                throw new InvalidOperationException(paymentResult.ErrorMessage);
            }

            // If payment is Fiado, validate credit limit before closing
            if (request.PaymentMethod == PaymentMethod.OnAccount && request.CustomerId.HasValue)
            {
                var customer = await _customerRepository.GetByIdAsync(request.CustomerId.Value, cancellationToken);
                if (customer is not null)
                {
                    var saldoDevedor = await _pendingPaymentService.GetOutstandingBalanceAsync(request.CustomerId.Value, cancellationToken);
                    var novoSaldo = saldoDevedor + order.TotalAmount;

                    if (customer.CreditLimit > 0 && novoSaldo > customer.CreditLimit)
                    {
                        throw new InvalidOperationException(
                            $"Credit limit exceeded. Current balance: {saldoDevedor:N2}, New order: {order.TotalAmount:N2}, Limit: {customer.CreditLimit:N2}.");
                    }

                    if (!customer.IsActive)
                    {
                        throw new InvalidOperationException("Inactive customer cannot place orders on account.");
                    }
                }
            }
        }

        order.Finalize();

        await _orderRepository.UpdateAsync(order, cancellationToken);

        // Trigger automatic stock deduction
        await _inventoryService.AutomaticOrderDeductionAsync(order.Id, order.OrderItems.ToList(), cancellationToken);

        // If payment is Fiado, create a pending payment
        if (hasPaymentInfo && request.PaymentMethod == PaymentMethod.OnAccount && request.CustomerId.HasValue)
        {
            await _pendingPaymentService.CreateForOrderAsync(
                request.OrderId,
                request.CustomerId.Value,
                order.TotalAmount,
                request.Notes,
                cancellationToken);
        }

        return MapToDto(order);
    }

    public async Task<OrderDto> CancelAsync(CancelOrderRequest request, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(request.OrderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        if (order.Status == OrderStatus.Cancelled)
        {
            throw new InvalidOperationException("Order has already been cancelled.");
        }

        // For all non-Cancelado statuses, mark as Cancelado and keep in database
        var wasDelivered = order.Status == OrderStatus.Completed || order.Status == OrderStatus.Ready;

        order.Cancel();

        await _orderRepository.UpdateAsync(order, cancellationToken);

        // If order was delivered/ready, restore stock
        if (wasDelivered)
        {
            await _inventoryService.RevertOrderDeductionAsync(order.Id, cancellationToken);
        }

        return MapToDto(order);
    }

    public async Task DeleteAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(orderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        await _orderRepository.DeleteAsync(order, cancellationToken);
    }

    public async Task<OrderDto> MarkAsReadyAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(orderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        if (order.Status != OrderStatus.InPreparation)
        {
            throw new InvalidOperationException("Only orders in preparation can be marked as ready.");
        }

        order.MarkAsReady();

        await _orderRepository.UpdateAsync(order, cancellationToken);

        return MapToDto(order);
    }

    public async Task<OrderDto> FinalizeAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(orderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        if (order.Status != OrderStatus.Ready)
        {
            throw new InvalidOperationException("Only ready orders can be finalized.");
        }

        if (!order.OrderItems.Any())
        {
            throw new InvalidOperationException("Pedido não pode ser finalizado sem itens.");
        }

        order.Finalize();

        await _orderRepository.UpdateAsync(order, cancellationToken);

        // Trigger automatic stock deduction
        await _inventoryService.AutomaticOrderDeductionAsync(order.Id, order.OrderItems.ToList(), cancellationToken);

        return MapToDto(order);
    }

    public async Task<OrderDto> StartPreparationAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdTrackedAsync(orderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        if (order.Status != OrderStatus.Open)
        {
            throw new InvalidOperationException("Only open orders can start preparation.");
        }

        order.StartPreparation();

        await _orderRepository.UpdateAsync(order, cancellationToken);

        return MapToDto(order);
    }

    public async Task<OrderDto> RecalculateWithPromotionsAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await _orderPromotionService.RecalculateWithPromotionsAsync(orderId, cancellationToken);
    }

    public async Task<IReadOnlyList<PromotionDto>> GetAppliedPromotionsAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await _orderPromotionService.GetAppliedPromotionsAsync(orderId, cancellationToken);
    }
}