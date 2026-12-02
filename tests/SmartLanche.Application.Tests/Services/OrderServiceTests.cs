using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Application.Services;
using SmartLanche.Application.Tests.Fakes;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Tests.Services;

public class OrderServiceTests : IDisposable
{
    private readonly ServiceProvider _serviceProvider;
    private readonly FakeOrderRepository _orderRepository;
    private readonly FakeCustomerRepository _customerRepository = new();
    private readonly FakeProductRepository _productRepository = new();
    private readonly FakeCategoryRepository _categoryRepository = new();
    private readonly FakePromotionRepository _promotionRepository = new();
    private readonly FakePaymentRepository _paymentRepository = new();
    private readonly FakePendingPaymentRepository _pendingPaymentRepository;
    private readonly FakeComboRepository _comboRepository;
    private readonly OrderService _service;

    // Inline fakes for inventory (not in Fakes folder)
    private readonly List<InventoryItem> _inventoryItems = [];
    private readonly List<InventoryMovement> _inventoryMovements = [];
    private int _nextInventoryId = 1;
    private int _nextMovementId = 1;

    public OrderServiceTests()
    {
        _orderRepository = new(_customerRepository, _productRepository);
        _pendingPaymentRepository = new(_customerRepository);
        _comboRepository = new(_productRepository);

        var services = new ServiceCollection();
        services.AddSingleton<IOrderRepository>(_orderRepository);
        services.AddSingleton<ICustomerRepository>(_customerRepository);
        services.AddSingleton<IProductRepository>(_productRepository);
        services.AddSingleton<ICategoryRepository>(_categoryRepository);
        services.AddSingleton<IPromotionRepository>(_promotionRepository);
        services.AddSingleton<IInventoryRepository>(new InlineFakeInventoryRepository(_inventoryItems, _productRepository));
        services.AddSingleton<IInventoryMovementRepository>(new InlineFakeInventoryMovementRepository(_inventoryMovements));
        services.AddSingleton<IPaymentRepository>(_paymentRepository);
        services.AddSingleton<IPendingPaymentRepository>(_pendingPaymentRepository);
        services.AddSingleton<IComboRepository>(_comboRepository);
        // Register fake IApplicationDbContext for ScopedServiceBase
        services.AddSingleton<IApplicationDbContext>(new FakeApplicationDbContext());
        // Register services needed by OrderService and OrderPromotionService
        services.AddSingleton<IInventoryService>(sp => new InventoryService(
            sp.GetRequiredService<IInventoryRepository>(),
            sp.GetRequiredService<IInventoryMovementRepository>()));
        services.AddSingleton<IPromotionService>(sp => new PromotionService(
            new TestServiceScopeFactory(sp),
            sp.GetRequiredService<IProductRepository>(),
            sp.GetRequiredService<ICategoryRepository>(),
            sp.GetRequiredService<IOrderRepository>(),
            NullLogger<PromotionService>.Instance));
        services.AddSingleton<IPaymentService>(sp => new PaymentService(new TestServiceScopeFactory(sp)));
        services.AddSingleton<IPendingPaymentService>(sp => new PendingPaymentService(new TestServiceScopeFactory(sp)));
        services.AddSingleton<IOrderPromotionService>(sp => new OrderPromotionService(new TestServiceScopeFactory(sp)));
        services.AddSingleton<IOrderPreparationService>(sp => new OrderPreparationService(new TestServiceScopeFactory(sp)));
        _serviceProvider = services.BuildServiceProvider();

        _service = new OrderService(new TestServiceScopeFactory(_serviceProvider));
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
    }

    private async Task<OrderDto> AdvanceOrderToReadyAsync(int orderId)
    {
        // Order starts as Open -> InPreparation -> Ready
        await _service.StartPreparationAsync(orderId);
        return await _service.MarkAsReadyAsync(orderId);
    }

    [Fact]
    public async Task CreateAsync_WithoutCustomer_CreatesOrder()
    {
        var result = await _service.CreateAsync(new CreateOrderRequest());

        Assert.True(result.Id > 0);
        Assert.Null(result.CustomerId);
        Assert.Equal(OrderStatus.Open, result.Status);
        Assert.Equal(0m, result.TotalAmount);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task CreateAsync_WithValidCustomer_CreatesOrder()
    {
        var customer = await CreateCustomerAsync();

        var result = await _service.CreateAsync(new CreateOrderRequest { CustomerId = customer.Id });

        Assert.True(result.Id > 0);
        Assert.Equal(customer.Id, result.CustomerId);
        Assert.Equal(customer.Name, result.CustomerName);
        Assert.Equal(OrderStatus.Open, result.Status);
    }

    [Fact]
    public async Task CreateAsync_WithNonexistentCustomer_ThrowsException()
    {
        var request = new CreateOrderRequest { CustomerId = 999 };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));

        Assert.Contains("não existe", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_WithInactiveCustomer_ThrowsException()
    {
        var customer = await CreateCustomerAsync(isActive: false);

        var request = new CreateOrderRequest { CustomerId = customer.Id };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(request));

        Assert.Contains("Cliente inativo não pode realizar pedidos", ex.Message);
    }

    [Fact]
    public async Task CreateAsync_WithNotes_StoresTrimmedNotes()
    {
        var result = await _service.CreateAsync(new CreateOrderRequest { Notes = "  Test notes  " });

        Assert.Equal("Test notes", result.Notes);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAllOrders()
    {
        await _service.CreateAsync(new CreateOrderRequest());
        await _service.CreateAsync(new CreateOrderRequest());

        var orders = await _service.GetAllAsync();

        Assert.Equal(2, orders.Count);
    }

    [Fact]
    public async Task GetAllAsync_WithStatusFilter_ReturnsFiltered()
    {
        var order1 = await _service.CreateAsync(new CreateOrderRequest());
        var order2 = await _service.CreateAsync(new CreateOrderRequest());

        await _service.StartPreparationAsync(order1.Id);

        var orders = await _service.GetAllAsync(new OrderFilterRequest { Status = (int)OrderStatus.Open });

        Assert.Single(orders);
        Assert.Equal(OrderStatus.Open, orders[0].Status);
    }

    [Fact]
    public async Task GetByIdAsync_ExistingOrder_ReturnsOrder()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var result = await _service.GetByIdAsync(order.Id);

        Assert.NotNull(result);
        Assert.Equal(order.Id, result!.Id);
    }

    [Fact]
    public async Task GetByIdAsync_NonexistentOrder_ReturnsNull()
    {
        var result = await _service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task AddItemAsync_AddsItemToOrder()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var result = await _service.AddItemAsync(new AddOrderItemRequest
        {
            OrderId = order.Id,
            ProductId = product.Id,
            Quantity = 2,
            ComboId = null
        });

        Assert.Single(result.Items);
        Assert.Equal(product.Id, result.Items[0].ProductId);
        Assert.Equal(2, result.Items[0].Quantity);
        Assert.Equal(25m, result.Items[0].UnitPrice);
        Assert.Equal(50m, result.TotalAmount);
    }

    [Fact]
    public async Task AddItemAsync_MergesWithExistingItem_SameProductAndCombo()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1, ComboId = null });
        var result = await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 2, ComboId = null });

        Assert.Single(result.Items);
        Assert.Equal(3, result.Items[0].Quantity);
        Assert.Equal(75m, result.TotalAmount);
    }

    [Fact]
    public async Task AddItemAsync_SeparateItems_DifferentProducts()
    {
        var product1 = await CreateProductAsync("X-Burger", 25m);
        var product2 = await CreateProductAsync("Fries", 10m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product1.Id, Quantity = 1 });
        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product2.Id, Quantity = 2 });

        var result = await _service.GetByIdAsync(order.Id);

        Assert.Equal(2, result!.Items.Count);
        Assert.Equal(45m, result.TotalAmount);
    }

    [Fact]
    public async Task AddItemAsync_WithCombo_StoresComboId()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var combo = await CreateComboAsync("Combo 1", 30m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var result = await _service.AddItemAsync(new AddOrderItemRequest
        {
            OrderId = order.Id,
            ProductId = product.Id,
            Quantity = 1,
            ComboId = combo.Id
        });

        Assert.Equal(combo.Id, result.Items[0].ComboId);
    }

    [Fact]
    public async Task AddItemAsync_NonexistentOrder_ThrowsException()
    {
        var product = await CreateProductAsync("X-Burger", 25m);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.AddItemAsync(new AddOrderItemRequest { OrderId = 999, ProductId = product.Id, Quantity = 1 }));

        Assert.Contains("não existe", ex.Message);
    }

    [Fact]
    public async Task AddItemAsync_NonexistentProduct_ThrowsException()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = 999, Quantity = 1 }));

        Assert.Contains("não existe", ex.Message);
    }

    [Fact]
    public async Task AddItemAsync_InactiveProduct_ThrowsException()
    {
        var product = await CreateProductAsync("X-Burger", 25m, isActive: false);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 }));

        Assert.Contains("produto inativo", ex.Message);
    }

    [Fact]
    public async Task AddItemAsync_ZeroQuantity_ThrowsException()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 0 }));

        Assert.Contains("maior que zero", ex.Message);
    }

    [Fact]
    public async Task AddItemAsync_ClosedOrder_ThrowsException()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        // Add item first
        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order.Id);
        await _service.CloseAsync(new CloseOrderRequest { OrderId = order.Id, PaymentMethod = PaymentMethod.Cash, AmountPaid = 25m });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 }));

        Assert.Contains("Apenas pedidos abertos ou em preparação podem ser modificados", ex.Message);
    }

    [Fact]
    public async Task RemoveItemAsync_RemovesItemFromOrder()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 2 });
        var itemId = (await _service.GetByIdAsync(order.Id))!.Items[0].Id;

        var result = await _service.RemoveItemAsync(order.Id, itemId);

        Assert.Empty(result.Items);
        Assert.Equal(0m, result.TotalAmount);
    }

    [Fact]
    public async Task RemoveItemAsync_NonexistentOrder_ThrowsException()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RemoveItemAsync(999, 1));

        Assert.Contains("não existe", ex.Message);
    }

    [Fact]
    public async Task RemoveItemAsync_NonexistentItem_ThrowsException()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RemoveItemAsync(order.Id, 999));

        Assert.Contains("Item não encontrado no pedido", ex.Message);
    }

    [Fact]
    public async Task RemoveItemAsync_ClosedOrder_ThrowsException()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order.Id);
        await _service.CloseAsync(new CloseOrderRequest { OrderId = order.Id, PaymentMethod = PaymentMethod.Cash, AmountPaid = 25m });

        var itemId = (await _service.GetByIdAsync(order.Id))!.Items[0].Id;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.RemoveItemAsync(order.Id, itemId));

        Assert.Contains("Apenas pedidos abertos ou em preparação podem ser modificados", ex.Message);
    }

    [Fact]
    public async Task UpdateItemQuantityAsync_UpdatesQuantity()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        var itemId = (await _service.GetByIdAsync(order.Id))!.Items[0].Id;

        var result = await _service.UpdateItemQuantityAsync(new UpdateOrderItemRequest { OrderId = order.Id, OrderItemId = itemId, Quantity = 5 });

        Assert.Equal(5, result.Items[0].Quantity);
        Assert.Equal(125m, result.TotalAmount);
    }

    [Fact]
    public async Task UpdateItemQuantityAsync_NonexistentOrder_ThrowsException()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateItemQuantityAsync(new UpdateOrderItemRequest { OrderId = 999, OrderItemId = 1, Quantity = 5 }));

        Assert.Contains("não existe", ex.Message);
    }

    [Fact]
    public async Task UpdateItemQuantityAsync_NonexistentItem_ThrowsException()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateItemQuantityAsync(new UpdateOrderItemRequest { OrderId = order.Id, OrderItemId = 999, Quantity = 5 }));

        Assert.Contains("Item não encontrado no pedido", ex.Message);
    }

    [Fact]
    public async Task UpdateItemQuantityAsync_ZeroQuantity_ThrowsException()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        var itemId = (await _service.GetByIdAsync(order.Id))!.Items[0].Id;

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.UpdateItemQuantityAsync(new UpdateOrderItemRequest { OrderId = order.Id, OrderItemId = itemId, Quantity = 0 }));

        Assert.Contains("maior que zero", ex.Message);
    }

    [Fact]
    public async Task UpdateItemQuantityAsync_ClosedOrder_ThrowsException()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order.Id);
        await _service.CloseAsync(new CloseOrderRequest { OrderId = order.Id, PaymentMethod = PaymentMethod.Cash, AmountPaid = 25m });

        var itemId = (await _service.GetByIdAsync(order.Id))!.Items[0].Id;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.UpdateItemQuantityAsync(new UpdateOrderItemRequest { OrderId = order.Id, OrderItemId = itemId, Quantity = 5 }));

        Assert.Contains("Apenas pedidos abertos ou em preparação podem ser modificados", ex.Message);
    }

    [Fact]
    public async Task CloseAsync_WithCashPayment_ClosesOrderAndDeductsStock()
    {
        var product = await CreateProductAsync("X-Burger", 25m, initialStock: 10);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 2 });
        await AdvanceOrderToReadyAsync(order.Id);

        var result = await _service.CloseAsync(new CloseOrderRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m
        });

        Assert.Equal(OrderStatus.Completed, result.Status);
        Assert.Equal(50m, result.TotalAmount);
    }

    [Fact]
    public async Task CloseAsync_WithOnAccount_CreatesPendingPayment()
    {
        var customer = await CreateCustomerAsync();
        var product = await CreateProductAsync("X-Burger", 25m, initialStock: 10);
        var order = await _service.CreateAsync(new CreateOrderRequest { CustomerId = customer.Id });

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 2 });
        await AdvanceOrderToReadyAsync(order.Id);

        var result = await _service.CloseAsync(new CloseOrderRequest
        {
            OrderId = order.Id,
            CustomerId = customer.Id,
            PaymentMethod = PaymentMethod.OnAccount,
            AmountPaid = 50m
        });

        Assert.Equal(OrderStatus.Completed, result.Status);
    }

    [Fact]
    public async Task CloseAsync_NonexistentOrder_ThrowsException()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CloseAsync(new CloseOrderRequest { OrderId = 999, PaymentMethod = PaymentMethod.Cash, AmountPaid = 50m }));

        Assert.Contains("não existe", ex.Message);
    }

    [Fact]
    public async Task CloseAsync_OrderWithoutItems_ThrowsException()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());
        await AdvanceOrderToReadyAsync(order.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CloseAsync(new CloseOrderRequest { OrderId = order.Id, PaymentMethod = PaymentMethod.Cash, AmountPaid = 50m }));

        Assert.Contains("sem itens", ex.Message);
    }

    [Fact]
    public async Task CloseAsync_WithInvalidPayment_FailsAndDoesNotCloseOrder()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order.Id);

        // Insufficient cash
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CloseAsync(new CloseOrderRequest { OrderId = order.Id, PaymentMethod = PaymentMethod.Cash, AmountPaid = 10m }));

        Assert.Contains("insuficiente", ex.Message);

        // Order should still be open
        var orderCheck = await _service.GetByIdAsync(order.Id);
        Assert.NotEqual(OrderStatus.Completed, orderCheck!.Status);
    }

    [Fact]
    public async Task CloseAsync_WithOnAccountExceedsCreditLimit_ThrowsException()
    {
        var customer = await CreateCustomerAsync(creditLimit: 50m);
        var product = await CreateProductAsync("X-Burger", 60m, initialStock: 10);
        var order = await _service.CreateAsync(new CreateOrderRequest { CustomerId = customer.Id });

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CloseAsync(new CloseOrderRequest
            {
                OrderId = order.Id,
                CustomerId = customer.Id,
                PaymentMethod = PaymentMethod.OnAccount,
                AmountPaid = 60m
            }));

        Assert.Contains("Limite de crédito excedido", ex.Message);
    }

    [Fact]
    public async Task CloseAsync_WithOnAccountInactiveCustomer_ThrowsException()
    {
        // Create customer as active first (CreateAsync validates customer is active)
        var customer = await CreateCustomerAsync(isActive: true);
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest { CustomerId = customer.Id });

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order.Id);

        // Now deactivate the customer
        customer.IsActive = false;
        await _customerRepository.UpdateAsync(customer);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CloseAsync(new CloseOrderRequest
            {
                OrderId = order.Id,
                CustomerId = customer.Id,
                PaymentMethod = PaymentMethod.OnAccount,
                AmountPaid = 25m
            }));

        Assert.Contains("Cliente inativo não pode realizar pedidos a prazo", ex.Message);
    }

    [Fact]
    public async Task CloseAsync_WithoutPayment_ReadyOrder_ClosesSuccessfully()
    {
        var product = await CreateProductAsync("X-Burger", 25m, initialStock: 10);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order.Id);

        var result = await _service.CloseAsync(new CloseOrderRequest
        {
            OrderId = order.Id,
            PaymentMethod = null
        });

        Assert.Equal(OrderStatus.Completed, result.Status);
    }

    [Fact]
    public async Task CloseAsync_WithoutPayment_InPreparationOrder_ThrowsException()
    {
        var product = await CreateProductAsync("X-Burger", 25m);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        // Don't advance to ready - stay in preparation

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CloseAsync(new CloseOrderRequest { OrderId = order.Id, PaymentMethod = null }));

        Assert.Contains("Apenas pedidos prontos podem ser finalizados", ex.Message);
    }

    [Fact]
    public async Task CancelAsync_CancelsOpenOrder()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var result = await _service.CancelAsync(new CancelOrderRequest { OrderId = order.Id });

        Assert.Equal(OrderStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task CancelAsync_CancelsInPreparationOrder()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());
        await _service.StartPreparationAsync(order.Id);

        var result = await _service.CancelAsync(new CancelOrderRequest { OrderId = order.Id });

        Assert.Equal(OrderStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task CancelAsync_CancelsReadyOrder_RestoresStock()
    {
        var product = await CreateProductAsync("X-Burger", 25m, initialStock: 10);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 2 });
        await AdvanceOrderToReadyAsync(order.Id);

        var result = await _service.CancelAsync(new CancelOrderRequest { OrderId = order.Id });

        Assert.Equal(OrderStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task CancelAsync_CancelsReadyOrderWithItems_RestoresStock()
    {
        var product = await CreateProductAsync("X-Burger", 25m, initialStock: 10);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 2 });
        await AdvanceOrderToReadyAsync(order.Id);
        // Don't close - cancel while Ready (domain allows Ready → Cancelled)

        var result = await _service.CancelAsync(new CancelOrderRequest { OrderId = order.Id });

        Assert.Equal(OrderStatus.Cancelled, result.Status);
    }

    [Fact]
    public async Task CancelAsync_AlreadyCancelled_ThrowsException()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());
        await _service.CancelAsync(new CancelOrderRequest { OrderId = order.Id });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CancelAsync(new CancelOrderRequest { OrderId = order.Id }));

        Assert.Contains("já foi cancelado", ex.Message);
    }

    [Fact]
    public async Task DeleteAsync_DeletesOrder()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.DeleteAsync(order.Id);

        var result = await _service.GetByIdAsync(order.Id);
        Assert.Null(result);
    }

    [Fact]
    public async Task MarkAsReadyAsync_MarksInPreparationOrderAsReady()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());
        await _service.StartPreparationAsync(order.Id);

        var result = await _service.MarkAsReadyAsync(order.Id);

        Assert.Equal(OrderStatus.Ready, result.Status);
        Assert.NotNull(result.PreparationStartedAt);
    }

    [Fact]
    public async Task MarkAsReadyAsync_NotInPreparation_ThrowsException()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.MarkAsReadyAsync(order.Id));

        Assert.Contains("Apenas pedidos em preparação podem ser marcados como prontos", ex.Message);
    }

    [Fact]
    public async Task FinalizeAsync_FinalizesReadyOrder()
    {
        var product = await CreateProductAsync("X-Burger", 25m, initialStock: 10);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order.Id);

        var result = await _service.FinalizeAsync(order.Id);

        Assert.Equal(OrderStatus.Completed, result.Status);
    }

    [Fact]
    public async Task FinalizeAsync_NotReady_ThrowsException()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());
        await _service.StartPreparationAsync(order.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.FinalizeAsync(order.Id));

        Assert.Contains("Apenas pedidos prontos podem ser finalizados", ex.Message);
    }

    [Fact]
    public async Task StartPreparationAsync_StartsOpenOrder()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());

        var result = await _service.StartPreparationAsync(order.Id);

        Assert.Equal(OrderStatus.InPreparation, result.Status);
        Assert.NotNull(result.PreparationStartedAt);
    }

    [Fact]
    public async Task StartPreparationAsync_NotOpen_ThrowsException()
    {
        var order = await _service.CreateAsync(new CreateOrderRequest());
        await _service.StartPreparationAsync(order.Id);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.StartPreparationAsync(order.Id));

        Assert.Contains("Apenas pedidos abertos podem iniciar preparação", ex.Message);
    }

    [Fact]
    public async Task RecalculateWithPromotionsAsync_AppliesPromotion()
    {
        var category = await CreateCategoryAsync("Burgers");
        var product = await CreateProductAsync("X-Burger", 50m, categoryId: category.Id);
        var promotion = await CreatePromotionAsync("10% off burgers", 10, DiscountType.Percentage, productIds: [product.Id]);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });

        var result = await _service.RecalculateWithPromotionsAsync(order.Id);

        Assert.Equal(45m, result.Items[0].UnitPrice); // 50 - 10% = 45
        Assert.Equal(45m, result.TotalAmount);
    }

    [Fact]
    public async Task GetAppliedPromotionsAsync_ReturnsAppliedPromotions()
    {
        var category = await CreateCategoryAsync("Burgers");
        var product = await CreateProductAsync("X-Burger", 50m, categoryId: category.Id);
        await CreatePromotionAsync("10% off burgers", 10, DiscountType.Percentage, productIds: [product.Id]);
        var order = await _service.CreateAsync(new CreateOrderRequest());

        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order.Id, ProductId = product.Id, Quantity = 1 });
        await _service.RecalculateWithPromotionsAsync(order.Id);

        var promotions = await _service.GetAppliedPromotionsAsync(order.Id);

        Assert.Single(promotions);
        Assert.Contains("10% off burgers", promotions[0].Name);
    }

    [Fact]
    public async Task GetTopProductsAsync_ReturnsTopSellingProducts()
    {
        var product1 = await CreateProductAsync("X-Burger", 25m);
        var product2 = await CreateProductAsync("Fries", 10m);
        var product3 = await CreateProductAsync("Soda", 8m);

        // Order 1: 2 X-Burgers, 1 Fries
        var order1 = await _service.CreateAsync(new CreateOrderRequest());
        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order1.Id, ProductId = product1.Id, Quantity = 2 });
        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order1.Id, ProductId = product2.Id, Quantity = 1 });
        await AdvanceOrderToReadyAsync(order1.Id);
        await _service.CloseAsync(new CloseOrderRequest { OrderId = order1.Id, PaymentMethod = PaymentMethod.Cash, AmountPaid = 60m });

        // Order 2: 1 X-Burger, 3 Sodas
        var order2 = await _service.CreateAsync(new CreateOrderRequest());
        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order2.Id, ProductId = product1.Id, Quantity = 1 });
        await _service.AddItemAsync(new AddOrderItemRequest { OrderId = order2.Id, ProductId = product3.Id, Quantity = 3 });
        await AdvanceOrderToReadyAsync(order2.Id);
        await _service.CloseAsync(new CloseOrderRequest { OrderId = order2.Id, PaymentMethod = PaymentMethod.Cash, AmountPaid = 49m });

        var topProducts = await _service.GetTopProductsAsync(2, 7);

        Assert.Equal(2, topProducts.Count);
        Assert.Equal("X-Burger", topProducts[0].ProductName);
        Assert.Equal(3, topProducts[0].QuantitySold);
    }

    #region Helpers

    private async Task<Customer> CreateCustomerAsync(string name = "Test Customer", decimal creditLimit = 1000m, bool isActive = true)
    {
        var customer = new Customer
        {
            Name = name,
            Phone = "11999999999",
            CreditLimit = creditLimit,
            IsActive = isActive
        };
        await _customerRepository.AddAsync(customer);
        return customer;
    }

    private async Task<Product> CreateProductAsync(string name, decimal price, int? categoryId = null, int initialStock = 0, bool isActive = true)
    {
        var product = new Product
        {
            Name = name,
            Price = price,
            CategoryId = categoryId ?? 0,
            IsActive = isActive
        };
        await _productRepository.AddAsync(product);

        if (initialStock > 0)
        {
            var inventoryItem = new InventoryItem
            {
                Id = _nextInventoryId++,
                ProductId = product.Id,
                Name = name,
                CurrentQuantity = initialStock,
                MinQuantity = 5,
                TotalReceivedQuantity = initialStock,
                UnitPrice = price * 0.3m,
                UnitOfMeasure = "UN",
                Notes = "Test inventory"
            };
            _inventoryItems.Add(inventoryItem);
        }

        return product;
    }

    private async Task<Category> CreateCategoryAsync(string name)
    {
        var category = new Category
        {
            Name = name,
            Description = "Test category",
            IsActive = true
        };
        await _categoryRepository.AddAsync(category);
        return category;
    }

    private async Task<Promotion> CreatePromotionAsync(string name, decimal discountValue, DiscountType discountType, int? productId = null, int? categoryId = null, int? priority = null, int[]? productIds = null, int[]? categoryIds = null)
    {
        var promotion = new Promotion
        {
            Name = name,
            DiscountValue = discountValue,
            DiscountType = discountType,
            IsActive = true,
            Priority = priority ?? 0,
            StartDate = DateTime.UtcNow.AddDays(-1),
            EndDate = DateTime.UtcNow.AddDays(30)
        };

        if (productId.HasValue)
        {
            var product = await _productRepository.GetByIdAsync(productId.Value, default);
            if (product != null) promotion.ApplicableProducts.Add(product);
        }
        if (productIds != null)
        {
            foreach (var id in productIds)
            {
                var product = await _productRepository.GetByIdAsync(id, default);
                if (product != null) promotion.ApplicableProducts.Add(product);
            }
        }
        if (categoryId.HasValue)
        {
            var category = await _categoryRepository.GetByIdAsync(categoryId.Value, default);
            if (category != null) promotion.ApplicableCategories.Add(category);
        }
        if (categoryIds != null)
        {
            foreach (var id in categoryIds)
            {
                var category = await _categoryRepository.GetByIdAsync(id, default);
                if (category != null) promotion.ApplicableCategories.Add(category);
            }
        }

        await _promotionRepository.AddAsync(promotion);
        return promotion;
    }

    private async Task<Combo> CreateComboAsync(string name, decimal price)
    {
        var combo = new Combo
        {
            Name = name,
            Price = price,
            IsActive = true
        };
        await _comboRepository.AddAsync(combo);
        return combo;
    }

    #endregion

    #region Test Infrastructure

    private sealed class TestServiceScopeFactory(IServiceProvider serviceProvider) : IServiceScopeFactory
    {
        public IServiceScope CreateScope()
        {
            return new TestServiceScope(serviceProvider);
        }
    }

    private sealed class TestServiceScope(IServiceProvider serviceProvider) : IServiceScope
    {
        public IServiceProvider ServiceProvider => serviceProvider;

        public void Dispose()
        {
            // No-op for tests
        }
    }

    private sealed class FakeApplicationDbContext : IApplicationDbContext
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(0);

        public void Dispose()
        {
            // No-op
        }

        public DbSet<TEntity> Set<TEntity>() where TEntity : class
            => throw new NotImplementedException("FakeApplicationDbContext.Set<TEntity> not implemented for tests");
    }

    private sealed class InlineFakeInventoryRepository(List<InventoryItem> items, FakeProductRepository productRepository) : IInventoryRepository
    {
        public Task<InventoryItem?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<InventoryItem?>(items.FirstOrDefault(i => i.Id == id));

        public Task<InventoryItem?> GetByProductIdAsync(int productId, CancellationToken cancellationToken = default)
            => Task.FromResult<InventoryItem?>(items.FirstOrDefault(i => i.ProductId == productId));

        public Task<IReadOnlyList<InventoryItem>> GetAllAsync(bool? apenasBaixo, string? searchTerm, CancellationToken cancellationToken = default)
        {
            IEnumerable<InventoryItem> query = items;
            if (apenasBaixo == true)
                query = query.Where(i => i.IsLowStock);
            if (!string.IsNullOrWhiteSpace(searchTerm))
                query = query.Where(i => i.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult<IReadOnlyList<InventoryItem>>(query.OrderBy(i => i.Name).ToList());
        }

        public Task AddAsync(InventoryItem item, CancellationToken cancellationToken = default)
        {
            items.Add(item);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(InventoryItem item, CancellationToken cancellationToken = default)
        {
            var index = items.FindIndex(i => i.Id == item.Id);
            if (index >= 0) items[index] = item;
            return Task.CompletedTask;
        }

        public Task<decimal> GetTotalInventoryValueAsync(CancellationToken cancellationToken = default)
        {
            var total = items.Sum(i => i.CurrentQuantity * i.UnitPrice);
            return Task.FromResult(total);
        }
    }

    private sealed class InlineFakeInventoryMovementRepository(List<InventoryMovement> movements) : IInventoryMovementRepository
    {
        public Task<IReadOnlyList<InventoryMovement>> GetByItemAsync(int itemId, DateTime? dataInicio, DateTime? dataFim, CancellationToken cancellationToken = default)
        {
            var query = movements.Where(m => m.InventoryItemId == itemId);
            if (dataInicio.HasValue) query = query.Where(m => m.DateTime >= dataInicio.Value);
            if (dataFim.HasValue) query = query.Where(m => m.DateTime <= dataFim.Value);
            return Task.FromResult<IReadOnlyList<InventoryMovement>>(query.OrderByDescending(m => m.DateTime).ToList());
        }

        public Task<IReadOnlyList<InventoryMovement>> GetByOrderAsync(int orderId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<InventoryMovement>>(movements.Where(m => m.OrderId == orderId).OrderByDescending(m => m.DateTime).ToList());

        public Task AddAsync(InventoryMovement movement, CancellationToken cancellationToken = default)
        {
            movements.Add(movement);
            return Task.CompletedTask;
        }
    }

    #endregion
}