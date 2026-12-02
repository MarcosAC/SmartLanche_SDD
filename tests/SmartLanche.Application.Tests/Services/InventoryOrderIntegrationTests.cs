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

public class InventoryOrderIntegrationTests : IDisposable
{
    private readonly ServiceProvider _serviceProvider;
    private readonly FakeProductRepository _productRepository = new();
    private readonly FakeCategoryRepository _categoryRepository = new();
    private readonly FakeCustomerRepository _customerRepository = new();
    private readonly FakeComboRepository _comboRepository;
    private readonly FakeOrderRepository _orderRepository;
    private readonly FakeInventoryRepository _inventoryRepository = new();
    private readonly FakeInventoryMovementRepository _inventoryMovementRepository = new();
    private readonly FakePromotionRepository _promotionRepository = new();
    private readonly ProductService _productService;
    private readonly ComboService _comboService;
    private readonly OrderService _orderService;
    private readonly InventoryService _inventoryService;

    public InventoryOrderIntegrationTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IProductRepository>(_productRepository);
        services.AddSingleton<ICategoryRepository>(_categoryRepository);
        services.AddSingleton<ICustomerRepository>(_customerRepository);
        services.AddSingleton<IOrderRepository>(_orderRepository = new(_customerRepository, _productRepository));
        services.AddSingleton<IComboRepository>(_comboRepository = new(_productRepository));
        services.AddSingleton<IPromotionRepository>(_promotionRepository);
        services.AddSingleton<IInventoryRepository>(_inventoryRepository);
        services.AddSingleton<IInventoryMovementRepository>(_inventoryMovementRepository);
        // Register fake IApplicationDbContext for ScopedServiceBase
        services.AddSingleton<IApplicationDbContext>(new FakeApplicationDbContext());

        // Register scope factory services
        services.AddSingleton<IInventoryService>(sp => new InventoryService(_inventoryRepository, _inventoryMovementRepository));
        services.AddSingleton<IPaymentService>(sp => new PaymentService(new TestServiceScopeFactory(sp)));
        services.AddSingleton<IPendingPaymentService>(sp => new PendingPaymentService(new TestServiceScopeFactory(sp)));
        services.AddSingleton<IOrderPromotionService>(sp => new OrderPromotionService(new TestServiceScopeFactory(sp)));
        services.AddSingleton<IOrderPreparationService>(sp => new OrderPreparationService(new TestServiceScopeFactory(sp)));

        _serviceProvider = services.BuildServiceProvider();

        // Create services in correct order (OrderService first since ComboService depends on it)
        _orderService = new OrderService(new TestServiceScopeFactory(_serviceProvider));
        _productService = new ProductService(new TestServiceScopeFactory(_serviceProvider));
        _comboService = new ComboService(new TestServiceScopeFactory(_serviceProvider), _productRepository, _orderRepository, _orderService, NullLogger<ComboService>.Instance);
        _inventoryService = new InventoryService(_inventoryRepository, _inventoryMovementRepository);

        // Seed category
        var category = new Category { Name = "Lanches", IsActive = true };
        _categoryRepository.AddAsync(category).Wait();
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
    }

    private async Task AdvanceOrderToReadyAsync(int orderId)
    {
        await _orderService.StartPreparationAsync(orderId);
        await _orderService.MarkAsReadyAsync(orderId);
    }

    [Fact]
    public async Task FullFlow_ProductWithInventory_OrderClosed_StockDeducted()
    {
        // Arrange - Create category
        var category = await CreateCategoryAsync("Lanches");

        // Act - Create product with inventory
        var product = await _productService.CreateAsync(new CreateProductRequest
        {
            Name = "X-Burguer",
            CategoryId = category.Id,
            Price = 25.50m,
            InventoryRequest = new CreateInventoryItemRequest
            {
                ProductId = null,
                Name = "X-Burguer 150g",
                CurrentQuantity = 50,
                MinQuantity = 10,
                TotalReceivedQuantity = 50,
                UnitPrice = 8.50m,
                UnitOfMeasure = "UN",
                Notes = "Estoque inicial"
            }
        });

        // Verify product created with inventory
        Assert.True(product.Id > 0);
        var inventoryItems = await _inventoryRepository.GetAllAsync(null, null, default);
        var item = inventoryItems.FirstOrDefault(i => i.ProductId == product.Id);
        Assert.NotNull(item);
        Assert.Equal(50, item.CurrentQuantity);

        // Create order
        var order = await _orderService.CreateAsync(new CreateOrderRequest());

        // Add product to order
        await _orderService.AddItemAsync(new AddOrderItemRequest
        {
            OrderId = order.Id,
            ProductId = product.Id,
            Quantity = 2
        });

        // Close order
        await AdvanceOrderToReadyAsync(order.Id);
        await _orderService.CloseAsync(new CloseOrderRequest { OrderId = order.Id });

        // Assert - Verify stock was deducted
        var updatedItem = await _inventoryRepository.GetByProductIdAsync(product.Id, default);
        Assert.NotNull(updatedItem);
        Assert.Equal(48, updatedItem.CurrentQuantity); // 50 - 2 = 48

        // Verify inventory movement was created
        var movements = await _inventoryMovementRepository.GetByOrderAsync(order.Id, default);
        Assert.Single(movements);
        Assert.Equal(InventoryMovementType.Exit, movements[0].Type);
        Assert.Equal(InventoryMovementReason.Sale, movements[0].Reason);
        Assert.Equal(2, movements[0].Quantity);
        Assert.Equal(order.Id, movements[0].OrderId);
    }

    [Fact]
    public async Task FullFlow_ComboWithComponents_OrderClosed_AllComponentsDeducted()
    {
        // Arrange - Create category
        var category = await CreateCategoryAsync("Lanches");

        // Create products with inventory
        var burger = await _productService.CreateAsync(new CreateProductRequest
        {
            Name = "Hambúrguer",
            CategoryId = category.Id,
            Price = 15m,
            InventoryRequest = new CreateInventoryItemRequest
            {
                ProductId = null,
                Name = "Hambúrguer 150g",
                CurrentQuantity = 30,
                MinQuantity = 5,
                TotalReceivedQuantity = 30,
                UnitPrice = 8m,
                UnitOfMeasure = "UN",
                Notes = null
            }
        });

        var fries = await _productService.CreateAsync(new CreateProductRequest
        {
            Name = "Batata Frita",
            CategoryId = category.Id,
            Price = 8m,
            InventoryRequest = new CreateInventoryItemRequest
            {
                ProductId = null,
                Name = "Batata Frita 200g",
                CurrentQuantity = 40,
                MinQuantity = 10,
                TotalReceivedQuantity = 40,
                UnitPrice = 3m,
                UnitOfMeasure = "UN",
                Notes = null
            }
        });

        var drink = await _productService.CreateAsync(new CreateProductRequest
        {
            Name = "Refrigerante",
            CategoryId = category.Id,
            Price = 6m,
            InventoryRequest = new CreateInventoryItemRequest
            {
                ProductId = null,
                Name = "Refrigerante 350ml",
                CurrentQuantity = 50,
                MinQuantity = 10,
                TotalReceivedQuantity = 50,
                UnitPrice = 2m,
                UnitOfMeasure = "UN",
                Notes = null
            }
        });

        // Create combo
        var combo = await _comboService.CreateAsync(new CreateComboRequest
        {
            Name = "Combo Completo",
            Description = "Hambúrguer + Batata + Refrigerante",
            Price = 25m,
            Items =
            [
                new CreateComboItemRequest { ProductId = burger.Id, Quantity = 1 },
                new CreateComboItemRequest { ProductId = fries.Id, Quantity = 1 },
                new CreateComboItemRequest { ProductId = drink.Id, Quantity = 1 }
            ]
        });

        // Create order
        var order = await _orderService.CreateAsync(new CreateOrderRequest());

        // Add combo to order (quantity = 2)
        await _comboService.AddComboToOrderAsync(order.Id, combo.Id, 2);

        // Close order
        await AdvanceOrderToReadyAsync(order.Id);
        await _orderService.CloseAsync(new CloseOrderRequest { OrderId = order.Id });

        // Assert - Verify all components were deducted
        var burgerItem = await _inventoryRepository.GetByProductIdAsync(burger.Id, default);
        var friesItem = await _inventoryRepository.GetByProductIdAsync(fries.Id, default);
        var drinkItem = await _inventoryRepository.GetByProductIdAsync(drink.Id, default);

        Assert.NotNull(burgerItem);
        Assert.NotNull(friesItem);
        Assert.NotNull(drinkItem);

        // 2 combos = 2 of each component
        Assert.Equal(28, burgerItem.CurrentQuantity); // 30 - 2 = 28
        Assert.Equal(38, friesItem.CurrentQuantity); // 40 - 2 = 38
        Assert.Equal(48, drinkItem.CurrentQuantity); // 50 - 2 = 48

        // Verify movements for each component with ComboId
        var movements = await _inventoryMovementRepository.GetByOrderAsync(order.Id, default);
        Assert.Equal(3, movements.Count);

        foreach (var movement in movements)
        {
            Assert.Equal(InventoryMovementType.Exit, movement.Type);
            Assert.Equal(InventoryMovementReason.Sale, movement.Reason);
            Assert.Equal(2, movement.Quantity);
            Assert.Equal(order.Id, movement.OrderId);
            Assert.Equal(combo.Id, movement.ComboId);
        }
    }

    [Fact]
    public async Task FullFlow_FinalizedOrderCannotBeCancelled()
    {
        // Arrange
        var category = await CreateCategoryAsync("Lanches");

        var product = await _productService.CreateAsync(new CreateProductRequest
        {
            Name = "X-Burguer",
            CategoryId = category.Id,
            Price = 25m,
            InventoryRequest = new CreateInventoryItemRequest
            {
                ProductId = null,
                Name = "X-Burguer",
                CurrentQuantity = 20,
                MinQuantity = 5,
                TotalReceivedQuantity = 20,
                UnitPrice = 8m,
                UnitOfMeasure = "UN",
                Notes = null
            }
        });

        var order = await _orderService.CreateAsync(new CreateOrderRequest());
        await _orderService.AddItemAsync(new AddOrderItemRequest
        {
            OrderId = order.Id,
            ProductId = product.Id,
            Quantity = 3
        });

        // Close order (Completed)
        await AdvanceOrderToReadyAsync(order.Id);
        await _orderService.CloseAsync(new CloseOrderRequest { OrderId = order.Id });

        // Verify stock deducted
        var itemAfterClose = await _inventoryRepository.GetByProductIdAsync(product.Id, default);
        Assert.Equal(17, itemAfterClose!.CurrentQuantity); // 20 - 3 = 17

        // Act & Assert - Cancel finalized order should throw exception
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _orderService.CancelAsync(new CancelOrderRequest { OrderId = order.Id }));

        // Verify stock NOT restored (order still Completed)
        var itemAfterCancelAttempt = await _inventoryRepository.GetByProductIdAsync(product.Id, default);
        Assert.Equal(17, itemAfterCancelAttempt!.CurrentQuantity); // Still 17, not restored

        // Verify no reversal movement created
        var movements = await _inventoryMovementRepository.GetByOrderAsync(order.Id, default);
        var reversalMovements = movements.Where(m => m.Reason == InventoryMovementReason.SaleReversal).ToList();
        Assert.Empty(reversalMovements);
    }

    [Fact]
    public async Task FullFlow_ProductWithoutInventory_OrderClosed_LogsWarningButDoesNotBlock()
    {
        // Arrange
        var category = await CreateCategoryAsync("Lanches");

        // Product WITHOUT inventory
        var product = await _productService.CreateAsync(new CreateProductRequest
        {
            Name = "X-Burguer",
            CategoryId = category.Id,
            Price = 25m
        });

        var order = await _orderService.CreateAsync(new CreateOrderRequest());
        await _orderService.AddItemAsync(new AddOrderItemRequest
        {
            OrderId = order.Id,
            ProductId = product.Id,
            Quantity = 2
        });

        // Act - Close order (should not throw)
        await AdvanceOrderToReadyAsync(order.Id);
        await _orderService.CloseAsync(new CloseOrderRequest { OrderId = order.Id });

        // Assert - Order closed successfully
        var closedOrder = await _orderRepository.GetByIdAsync(order.Id, default);
        Assert.Equal(OrderStatus.Completed, closedOrder!.Status);

        // Verify NO log movement was created for product without inventory (current behavior)
        var movements = await _inventoryMovementRepository.GetByOrderAsync(order.Id, default);
        Assert.Empty(movements);
    }

    [Fact]
    public async Task FullFlow_InsufficientStock_OrderClosed_AllowsNegativeWithAlert()
    {
        // Arrange
        var category = await CreateCategoryAsync("Lanches");

        var product = await _productService.CreateAsync(new CreateProductRequest
        {
            Name = "X-Burguer",
            CategoryId = category.Id,
            Price = 25m,
            InventoryRequest = new CreateInventoryItemRequest
            {
                ProductId = null,
                Name = "X-Burguer",
                CurrentQuantity = 5,
                MinQuantity = 5,
                TotalReceivedQuantity = 5,
                UnitPrice = 8m,
                UnitOfMeasure = "UN",
                Notes = null
            }
        });

        var order = await _orderService.CreateAsync(new CreateOrderRequest());
        await _orderService.AddItemAsync(new AddOrderItemRequest
        {
            OrderId = order.Id,
            ProductId = product.Id,
            Quantity = 10 // More than available stock
        });

        // Act - Close order (should allow negative stock)
        await AdvanceOrderToReadyAsync(order.Id);
        await _orderService.CloseAsync(new CloseOrderRequest { OrderId = order.Id });

        // Assert - Stock went negative
        var item = await _inventoryRepository.GetByProductIdAsync(product.Id, default);
        Assert.Equal(-5, item!.CurrentQuantity); // 5 - 10 = -5
        Assert.True(item.IsOutOfStock);
    }

    private async Task<Category> CreateCategoryAsync(string name)
    {
        var category = new Category { Name = name, IsActive = true };
        await _categoryRepository.AddAsync(category);
        return category;
    }

    private async Task<Customer> CreateCustomerAsync(string name = "Test", string phone = "11999999999", decimal creditLimit = 0m)
    {
        var customer = new Customer { Name = name, Phone = phone, IsActive = true, CreditLimit = creditLimit };
        await _customerRepository.AddAsync(customer);
        return customer;
    }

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

    private sealed class FakeCategoryRepository : ICategoryRepository
    {
        private readonly List<Category> _categories = [];
        private int _nextId = 1;

        public Task<IReadOnlyList<Category>> GetAllAsync(bool? isActive = null, CancellationToken cancellationToken = default)
        {
            IEnumerable<Category> query = _categories;
            if (isActive.HasValue)
                query = query.Where(c => c.IsActive == isActive.Value);
            return Task.FromResult<IReadOnlyList<Category>>(query.OrderBy(c => c.Name).ToList());
        }

        public Task<Category?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Category?>(_categories.FirstOrDefault(c => c.Id == id));

        public Task<bool> ExistsByNormalizedNameAsync(string normalizedName, int? excludeId = null, CancellationToken cancellationToken = default)
        {
            var exists = _categories.Any(c => c.Id != excludeId && c.Name.Trim().ToUpperInvariant() == normalizedName);
            return Task.FromResult(exists);
        }

        public Task AddAsync(Category category, CancellationToken cancellationToken = default)
        {
            category.Id = _nextId++;
            _categories.Add(category);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Category category, CancellationToken cancellationToken = default)
        {
            var index = _categories.FindIndex(c => c.Id == category.Id);
            if (index >= 0) _categories[index] = category;
            return Task.CompletedTask;
        }

        public Task AddComboAsync(Combo combo, CancellationToken cancellationToken = default)
        {
            combo.Id = _nextId++;
            _combos.Add(combo);
            return Task.CompletedTask;
        }

        private readonly List<Combo> _combos = [];
    }

    private sealed class FakeProductRepository : IProductRepository
    {
        private readonly List<Product> _products = [];
        private readonly List<InventoryItem> _inventoryItems = [];
        private int _nextId = 1;
        private int _nextInventoryId = 1;

        public Task<IReadOnlyList<Product>> GetAllAsync(bool? isActive = null, CancellationToken cancellationToken = default)
        {
            IEnumerable<Product> query = _products;
            if (isActive.HasValue)
                query = query.Where(p => p.IsActive == isActive.Value);
            return Task.FromResult<IReadOnlyList<Product>>(query.OrderBy(p => p.Name).ToList());
        }

        public Task<Product?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Product?>(_products.FirstOrDefault(p => p.Id == id));

        public Task AddAsync(Product product, CancellationToken cancellationToken = default)
        {
            product.Id = _nextId++;
            _products.Add(product);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Product product, CancellationToken cancellationToken = default)
        {
            var index = _products.FindIndex(p => p.Id == product.Id);
            if (index >= 0) _products[index] = product;
            return Task.CompletedTask;
        }

        public Task AddInventoryItemAsync(InventoryItem item, CancellationToken cancellationToken = default)
        {
            item.Id = _nextInventoryId++;
            item.Product = _products.FirstOrDefault(p => p.Id == item.ProductId);
            _inventoryItems.Add(item);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCustomerRepository : ICustomerRepository
    {
        private readonly List<Customer> _customers = [];
        private int _nextId = 1;

        public Task<IReadOnlyList<Customer>> GetAllAsync(bool? isActive = null, CancellationToken cancellationToken = default)
        {
            IEnumerable<Customer> query = _customers;
            if (isActive.HasValue)
                query = query.Where(c => c.IsActive == isActive.Value);
            return Task.FromResult<IReadOnlyList<Customer>>(query.ToList());
        }

        public Task<Customer?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Customer?>(_customers.FirstOrDefault(c => c.Id == id));

        public Task AddAsync(Customer customer, CancellationToken cancellationToken = default)
        {
            customer.Id = _nextId++;
            _customers.Add(customer);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Customer customer, CancellationToken cancellationToken = default)
        {
            var index = _customers.FindIndex(c => c.Id == customer.Id);
            if (index >= 0) _customers[index] = customer;
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult(_customers.Any(c => c.Id == id));
    }

    private sealed class FakeComboRepository : IComboRepository
    {
        private readonly List<Combo> _combos = [];
        private readonly FakeProductRepository _productRepository;
        private int _nextId = 1;

        public FakeComboRepository(FakeProductRepository productRepository)
        {
            _productRepository = productRepository;
        }

        public Task<IReadOnlyList<Combo>> GetAllAsync(bool? isActive = null, CancellationToken cancellationToken = default)
        {
            IEnumerable<Combo> query = _combos;
            if (isActive.HasValue)
                query = query.Where(c => c.IsActive == isActive.Value);
            return Task.FromResult<IReadOnlyList<Combo>>(query.OrderBy(c => c.Name).ToList());
        }

        public Task<Combo?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Combo?>(_combos.FirstOrDefault(c => c.Id == id));

        public Task<Combo?> GetWithItemsAsync(int id, CancellationToken cancellationToken = default)
        {
            var combo = _combos.FirstOrDefault(c => c.Id == id);
            if (combo != null)
            {
                // Load product names
                foreach (var item in combo.ComboItems)
                {
                    var product = _productRepository.GetByIdAsync(item.ProductId, cancellationToken).Result;
                    if (product != null) item.Product = product;
                }
            }
            return Task.FromResult<Combo?>(combo);
        }

        public Task<Combo?> GetWithItemsTrackedAsync(int id, CancellationToken cancellationToken = default)
            => GetWithItemsAsync(id, cancellationToken);

        public Task<Combo?> GetByIdTrackedAsync(int id, CancellationToken cancellationToken = default)
            => GetByIdAsync(id, cancellationToken);

        public Task<IReadOnlyList<Combo>> GetAvailableAsync(CancellationToken cancellationToken = default)
        {
            var available = _combos.Where(c => c.IsAvailable).OrderBy(c => c.Name).ToList();
            return Task.FromResult<IReadOnlyList<Combo>>(available);
        }

        public Task AddAsync(Combo combo, CancellationToken cancellationToken = default)
        {
            combo.Id = _nextId++;
            _combos.Add(combo);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Combo combo, CancellationToken cancellationToken = default)
        {
            var index = _combos.FindIndex(c => c.Id == combo.Id);
            if (index >= 0) _combos[index] = combo;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Combo combo, CancellationToken cancellationToken = default)
        {
            _combos.Remove(combo);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeOrderRepository : IOrderRepository
    {
        private readonly List<Order> _orders = [];
        private readonly FakeCustomerRepository _customerRepository;
        private readonly FakeProductRepository _productRepository;
        private int _nextId = 1;

        public FakeOrderRepository(FakeCustomerRepository customerRepository, FakeProductRepository productRepository)
        {
            _customerRepository = customerRepository;
            _productRepository = productRepository;
        }

        public Task<IReadOnlyList<Order>> GetAllAsync(int? status = null, int? customerId = null, DateTime? dateFrom = null, DateTime? dateTo = null, string? searchTerm = null, string? sortBy = null, bool sortDescending = true, bool excludeCancelled = true, CancellationToken cancellationToken = default)
        {
            IEnumerable<Order> query = _orders;
            if (status.HasValue)
                query = query.Where(o => o.Status == (OrderStatus)status.Value);
            if (customerId.HasValue)
                query = query.Where(o => o.CustomerId == customerId.Value);
            if (dateFrom.HasValue)
                query = query.Where(o => o.OrderDate >= dateFrom.Value);
            if (dateTo.HasValue)
                query = query.Where(o => o.OrderDate <= dateTo.Value);
            if (excludeCancelled)
                query = query.Where(o => o.Status != OrderStatus.Cancelled);

            var result = sortDescending ? query.OrderByDescending(o => o.OrderDate) : query.OrderBy(o => o.OrderDate);
            return Task.FromResult<IReadOnlyList<Order>>(result.ToList());
        }

        public Task<Order?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Order?>(_orders.FirstOrDefault(o => o.Id == id));

        public Task<Order?> GetByIdTrackedAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Order?>(_orders.FirstOrDefault(o => o.Id == id));

        public Task AddAsync(Order order, CancellationToken cancellationToken = default)
        {
            order.Id = _nextId++;
            _orders.Add(order);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Order order, CancellationToken cancellationToken = default)
        {
            var index = _orders.FindIndex(o => o.Id == order.Id);
            if (index >= 0) _orders[index] = order;
            return Task.CompletedTask;
        }

        public Task<Order?> GetOpenOrderAsync(int? customerId = null, CancellationToken cancellationToken = default)
            => Task.FromResult<Order?>(_orders.Where(o => (o.Status == OrderStatus.Open || o.Status == OrderStatus.InPreparation) && (!customerId.HasValue || o.CustomerId == customerId)).OrderByDescending(o => o.OrderDate).FirstOrDefault());

        public Task<bool> ExistsOpenOrderForCustomerAsync(int customerId, CancellationToken cancellationToken = default)
            => Task.FromResult(_orders.Any(o => o.CustomerId == customerId && (o.Status == OrderStatus.Open || o.Status == OrderStatus.InPreparation)));

        public Task<IReadOnlyList<OrderItem>> GetItemsByOrderAsync(int orderId, CancellationToken cancellationToken = default)
        {
            var order = _orders.FirstOrDefault(o => o.Id == orderId);
            if (order == null) return Task.FromResult((IReadOnlyList<OrderItem>)Enumerable.Empty<OrderItem>().ToList().AsReadOnly());

            foreach (var item in order.OrderItems)
            {
                item.Product = _productRepository.GetByIdAsync(item.ProductId, cancellationToken).Result;
            }

            return Task.FromResult((IReadOnlyList<OrderItem>)order.OrderItems.ToList().AsReadOnly());
        }

        public Task DeleteAsync(Order order, CancellationToken cancellationToken = default)
        {
            _orders.RemoveAll(o => o.Id == order.Id);
            return Task.CompletedTask;
        }
    }

    private sealed class FakePromotionService : IPromotionService
    {
        public Task<IReadOnlyList<PromotionDto>> GetAllAsync(bool? isActive = null, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PromotionDto>>([]);

        public Task<PromotionDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<PromotionDto?>(null);

        public Task<PromotionDto> CreateAsync(CreatePromotionRequest request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<PromotionDto> UpdateAsync(UpdatePromotionRequest request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task DeactivateAsync(int id, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ReactivateAsync(int id, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<decimal> CalculateDiscountAsync(int orderId, DateTime date, CancellationToken cancellationToken = default)
            => Task.FromResult(0m);

        public Task<IReadOnlyList<PromotionDto>> GetEligiblePromotionsAsync(int orderId, DateTime date, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PromotionDto>>([]);
    }

    private sealed class FakeInventoryRepository : IInventoryRepository
    {
        private readonly List<InventoryItem> _items = [];
        private int _nextId = 1;

        public Task<InventoryItem?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<InventoryItem?>(_items.FirstOrDefault(i => i.Id == id));

        public Task<InventoryItem?> GetByProductIdAsync(int productId, CancellationToken cancellationToken = default)
            => Task.FromResult<InventoryItem?>(_items.FirstOrDefault(i => i.ProductId == productId));

        public Task<IReadOnlyList<InventoryItem>> GetAllAsync(bool? apenasBaixo, string? searchTerm, CancellationToken cancellationToken = default)
        {
            IEnumerable<InventoryItem> query = _items;
            if (apenasBaixo == true)
                query = query.Where(i => i.IsLowStock);
            if (!string.IsNullOrWhiteSpace(searchTerm))
                query = query.Where(i => i.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult<IReadOnlyList<InventoryItem>>(query.OrderBy(i => i.Name).ToList());
        }

        public Task AddAsync(InventoryItem item, CancellationToken cancellationToken = default)
        {
            item.Id = _nextId++;
            _items.Add(item);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(InventoryItem item, CancellationToken cancellationToken = default)
        {
            var index = _items.FindIndex(i => i.Id == item.Id);
            if (index >= 0) _items[index] = item;
            return Task.CompletedTask;
        }

        public Task<decimal> GetTotalInventoryValueAsync(CancellationToken cancellationToken = default)
        {
            var total = _items.Sum(i => i.CurrentQuantity * i.UnitPrice);
            return Task.FromResult(total);
        }
    }

    private sealed class FakeInventoryMovementRepository : IInventoryMovementRepository
    {
        private readonly List<InventoryMovement> _movements = [];
        private int _nextId = 1;

        public Task<IReadOnlyList<InventoryMovement>> GetByItemAsync(int itemId, DateTime? dataInicio, DateTime? dataFim, CancellationToken cancellationToken = default)
        {
            var query = _movements.Where(m => m.InventoryItemId == itemId);
            if (dataInicio.HasValue) query = query.Where(m => m.DateTime >= dataInicio.Value);
            if (dataFim.HasValue) query = query.Where(m => m.DateTime <= dataFim.Value);
            return Task.FromResult<IReadOnlyList<InventoryMovement>>(query.OrderByDescending(m => m.DateTime).ToList());
        }

        public Task<IReadOnlyList<InventoryMovement>> GetByOrderAsync(int orderId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<InventoryMovement>>(_movements.Where(m => m.OrderId == orderId).OrderByDescending(m => m.DateTime).ToList());

        public Task AddAsync(InventoryMovement movement, CancellationToken cancellationToken = default)
        {
            movement.Id = _nextId++;
            _movements.Add(movement);
            return Task.CompletedTask;
        }
    }

    #endregion
}