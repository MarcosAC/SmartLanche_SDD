using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Application.Services;
using SmartLanche.Application.Tests.Fakes;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Tests.Services;

public class PendingPaymentServiceTests
{
    private readonly FakeCustomerRepository _customerRepository = new();
    private readonly FakeProductRepository _productRepository = new();
    private readonly FakeCategoryRepository _categoryRepository = new();
    private readonly FakePendingPaymentRepository _pendingPaymentRepository;
    private readonly FakeOrderRepository _orderRepository;
    private readonly PendingPaymentService _service;

    public PendingPaymentServiceTests()
    {
        _orderRepository = new(_customerRepository, _productRepository);
        _pendingPaymentRepository = new(_customerRepository);

        // Create a test scope factory that provides our fake repositories
        var services = new ServiceCollection();
        services.AddSingleton<IPendingPaymentRepository>(_pendingPaymentRepository);
        services.AddSingleton<IOrderRepository>(_orderRepository);
        services.AddSingleton<ICustomerRepository>(_customerRepository);
        services.AddSingleton<IProductRepository>(_productRepository);
        services.AddSingleton<ICategoryRepository>(_categoryRepository);
        services.AddSingleton<IApplicationDbContext>(new FakeApplicationDbContext());
        var serviceProvider = services.BuildServiceProvider();

        var scopeFactory = new TestServiceScopeFactory(serviceProvider);
        _service = new PendingPaymentService(scopeFactory);
    }

    #region RegisterPaymentAsync - Validations

    [Fact]
    public async Task RegisterPaymentAsync_NonexistentPendingPayment_ReturnsFailure()
    {
        var request = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = 999,
            Amount = 50m,
            PaymentMethod = PaymentMethod.Cash,
            Notes = "Test"
        };

        var result = await _service.RegisterPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("not found", result.ErrorMessage!);
    }

    [Fact]
    public async Task RegisterPaymentAsync_AlreadyPaid_ReturnsFailure()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);
        var pending = await _service.CreateForOrderAsync(order.Id, customer.Id, 100m, "Test");

        // Pay off the pending payment
        var payRequest = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = 100m,
            PaymentMethod = PaymentMethod.Cash,
            Notes = "Full payment"
        };
        await _service.RegisterPaymentAsync(payRequest);

        // Try to pay again
        var payRequest2 = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = 50m,
            PaymentMethod = PaymentMethod.Cash,
            Notes = "Extra payment"
        };
        var result = await _service.RegisterPaymentAsync(payRequest2);

        Assert.False(result.Success);
        Assert.Contains("already paid", result.ErrorMessage!);
    }

    [Fact]
    public async Task RegisterPaymentAsync_AmountExceedsBalance_ReturnsFailure()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);
        var pending = await _service.CreateForOrderAsync(order.Id, customer.Id, 100m, "Test");

        var payRequest = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = 150m,
            PaymentMethod = PaymentMethod.Cash,
            Notes = "Overpayment"
        };
        var result = await _service.RegisterPaymentAsync(payRequest);

        Assert.False(result.Success);
        Assert.Contains("exceeds", result.ErrorMessage!);
    }

    [Fact]
    public async Task RegisterPaymentAsync_ZeroAmount_ReturnsFailure()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);
        var pending = await _service.CreateForOrderAsync(order.Id, customer.Id, 100m, "Test");

        var payRequest = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = 0m,
            PaymentMethod = PaymentMethod.Cash,
            Notes = "Zero"
        };
        var result = await _service.RegisterPaymentAsync(payRequest);

        Assert.False(result.Success);
        Assert.Contains("greater than zero", result.ErrorMessage!);
    }

    [Fact]
    public async Task RegisterPaymentAsync_NegativeAmount_ReturnsFailure()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);
        var pending = await _service.CreateForOrderAsync(order.Id, customer.Id, 100m, "Test");

        var payRequest = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = -10m,
            PaymentMethod = PaymentMethod.Cash,
            Notes = "Negative"
        };
        var result = await _service.RegisterPaymentAsync(payRequest);

        Assert.False(result.Success);
        Assert.Contains("greater than zero", result.ErrorMessage!);
    }

    #endregion

    #region RegisterPaymentAsync - Success Cases

    [Fact]
    public async Task RegisterPaymentAsync_FullPayment_MarksAsPaid()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);
        var pending = await _service.CreateForOrderAsync(order.Id, customer.Id, 100m, "Test");

        var payRequest = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = 100m,
            PaymentMethod = PaymentMethod.Cash,
            Notes = "Full payment"
        };
        var result = await _service.RegisterPaymentAsync(payRequest);

        Assert.True(result.Success);
        Assert.Equal(100m, result.PendingPayment!.AmountPaid);
        Assert.Equal(PaymentStatus.Paid, result.PendingPayment.PaymentStatus);
        Assert.Null(result.ErrorMessage);

        // Verify pending payment was updated
        var updated = await _service.GetByIdAsync(pending.Id);
        Assert.Equal(PaymentStatus.Paid, updated!.PaymentStatus);
        Assert.Equal(100m, updated.AmountPaid);
    }

    [Fact]
    public async Task RegisterPaymentAsync_PartialPayment_UpdatesBalance()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);
        var pending = await _service.CreateForOrderAsync(order.Id, customer.Id, 100m, "Test");

        var payRequest = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = 30m,
            PaymentMethod = PaymentMethod.Pix,
            Notes = "Partial"
        };
        var result = await _service.RegisterPaymentAsync(payRequest);

        Assert.True(result.Success);
        Assert.Equal(30m, result.PendingPayment!.AmountPaid);
        // Entity doesn't set Partial status - remains Unpaid until fully paid
        Assert.Equal(PaymentStatus.Unpaid, result.PendingPayment.PaymentStatus);

        // Second partial payment - completes the payment
        var payRequest2 = new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = 70m,
            PaymentMethod = PaymentMethod.CreditCard,
            Notes = "Rest"
        };
        var result2 = await _service.RegisterPaymentAsync(payRequest2);

        Assert.True(result2.Success);
        // AmountPaid is the total amount paid (30 + 70 = 100)
        Assert.Equal(100m, result2.PendingPayment!.AmountPaid);
        Assert.Equal(PaymentStatus.Paid, result2.PendingPayment.PaymentStatus);
    }

    #endregion

    #region CreateForOrderAsync

    [Fact]
    public async Task CreateForOrderAsync_ValidData_CreatesPendingPayment()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);

        var pending = await _service.CreateForOrderAsync(order.Id, customer.Id, 250m, "Venda fiado");

        Assert.True(pending.Id > 0);
        Assert.Equal(order.Id, pending.OrderId);
        Assert.Equal(customer.Id, pending.CustomerId);
        Assert.Equal(250m, pending.OriginalAmount);
        Assert.Equal(250m, pending.PendingBalance);
        Assert.Equal(0m, pending.AmountPaid);
        Assert.Equal(PaymentStatus.Unpaid, pending.PaymentStatus);
        Assert.Equal("Venda fiado", pending.Notes);
        Assert.NotNull(pending.DateTime);
        Assert.Equal(customer.Name, pending.CustomerName);
    }

    [Fact]
    public async Task CreateForOrderAsync_NonexistentOrder_ThrowsException()
    {
        var customer = await CreateCustomerAsync();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateForOrderAsync(999, customer.Id, 100m, "Test"));

        Assert.Contains("does not exist", ex.Message);
    }

    [Fact]
    public async Task CreateForOrderAsync_NonexistentCustomer_ThrowsException()
    {
        var order = await CreateOrderAsync(1);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateForOrderAsync(order.Id, 999, 100m, "Test"));

        Assert.Contains("does not exist", ex.Message);
    }

    #endregion

    #region GetByIdAsync

    [Fact]
    public async Task GetByIdAsync_ExistingPendingPayment_ReturnsPendingPayment()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);
        var created = await _service.CreateForOrderAsync(order.Id, customer.Id, 100m, "Test");

        var result = await _service.GetByIdAsync(created.Id);

        Assert.NotNull(result);
        Assert.Equal(created.Id, result!.Id);
        Assert.Equal(customer.Name, result.CustomerName);
    }

    [Fact]
    public async Task GetByIdAsync_Nonexistent_ReturnsNull()
    {
        var result = await _service.GetByIdAsync(999);

        Assert.Null(result);
    }

    #endregion

    #region GetAllAsync

    [Fact]
    public async Task GetAllAsync_ReturnsAllPendingPayments()
    {
        var customer = await CreateCustomerAsync();
        var order1 = await CreateOrderAsync(customer.Id);
        var order2 = await CreateOrderAsync(customer.Id);

        await _service.CreateForOrderAsync(order1.Id, customer.Id, 100m, "A");
        await _service.CreateForOrderAsync(order2.Id, customer.Id, 200m, "B");

        var result = await _service.GetAllAsync();

        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task GetByStatusAsync_ReturnsFiltered()
    {
        var customer = await CreateCustomerAsync();
        var order1 = await CreateOrderAsync(customer.Id);
        var order2 = await CreateOrderAsync(customer.Id);

        var pending1 = await _service.CreateForOrderAsync(order1.Id, customer.Id, 100m, "A");
        var pending2 = await _service.CreateForOrderAsync(order2.Id, customer.Id, 200m, "B");

        await _service.RegisterPaymentAsync(new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending1.Id,
            Amount = 100m,
            PaymentMethod = PaymentMethod.Cash
        });

        var result = await _service.GetByStatusAsync(PaymentStatus.Unpaid);

        Assert.Single(result);
        Assert.Equal(pending2.Id, result[0].Id);
    }

    #endregion

    #region GetByCustomerIdAsync

    [Fact]
    public async Task GetByCustomerIdAsync_ReturnsCustomerPendingPayments()
    {
        var customer1 = await CreateCustomerAsync("John", "11999991111");
        var customer2 = await CreateCustomerAsync("Mary", "11999992222");
        var order1 = await CreateOrderAsync(customer1.Id);
        var order2 = await CreateOrderAsync(customer2.Id);

        await _service.CreateForOrderAsync(order1.Id, customer1.Id, 100m, "A");
        await _service.CreateForOrderAsync(order2.Id, customer2.Id, 200m, "B");

        var result = await _service.GetByCustomerIdAsync(customer1.Id);

        Assert.Single(result);
        Assert.Equal(customer1.Id, result[0].CustomerId);
    }

    [Fact]
    public async Task GetByCustomerIdAsync_NonexistentCustomer_ReturnsEmpty()
    {
        var result = await _service.GetByCustomerIdAsync(999);

        Assert.Empty(result);
    }

    #endregion

    #region GetOutstandingBalanceAsync

    [Fact]
    public async Task GetOutstandingBalanceAsync_ReturnsCorrectSum()
    {
        var customer = await CreateCustomerAsync();
        var order1 = await CreateOrderAsync(customer.Id);
        var order2 = await CreateOrderAsync(customer.Id);

        await _service.CreateForOrderAsync(order1.Id, customer.Id, 100m, "A");
        await _service.CreateForOrderAsync(order2.Id, customer.Id, 200m, "B");

        var balance = await _service.GetOutstandingBalanceAsync(customer.Id);

        Assert.Equal(300m, balance);
    }

    [Fact]
    public async Task GetOutstandingBalanceAsync_WithPartialPayments_ReturnsRemainingBalance()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(customer.Id);
        var pending = await _service.CreateForOrderAsync(order.Id, customer.Id, 100m, "Test");

        await _service.RegisterPaymentAsync(new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending.Id,
            Amount = 30m,
            PaymentMethod = PaymentMethod.Cash
        });

        var balance = await _service.GetOutstandingBalanceAsync(customer.Id);

        Assert.Equal(70m, balance);
    }

    #endregion

    #region GetDebtorsAsync

    [Fact]
    public async Task GetDebtorsAsync_ReturnsDebtorsOrderedByBalanceDesc()
    {
        var customer1 = await CreateCustomerAsync("John", "11999991111");
        var customer2 = await CreateCustomerAsync("Mary", "11999992222");
        var customer3 = await CreateCustomerAsync("Peter", "11999993333");

        var order1 = await CreateOrderAsync(customer1.Id);
        var order2 = await CreateOrderAsync(customer2.Id);
        var order3 = await CreateOrderAsync(customer3.Id);

        // John: 500 debt (100 + 400) - needs two different orders
        var order1b = await CreateOrderAsync(customer1.Id);
        await _service.CreateForOrderAsync(order1.Id, customer1.Id, 100m, "A");
        await _service.CreateForOrderAsync(order1b.Id, customer1.Id, 400m, "B");

        // Mary: 200 debt (300 - 100 paid)
        var pending2 = await _service.CreateForOrderAsync(order2.Id, customer2.Id, 300m, "B");
        await _service.RegisterPaymentAsync(new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending2.Id,
            Amount = 100m,
            PaymentMethod = PaymentMethod.Cash,
            Notes = "Part"
        });

        // Peter: 0 debt (paid off)
        var pending3 = await _service.CreateForOrderAsync(order3.Id, customer3.Id, 100m, "C");
        await _service.RegisterPaymentAsync(new RegisterPendingPaymentRequest
        {
            PendingPaymentId = pending3.Id,
            Amount = 100m,
            PaymentMethod = PaymentMethod.Pix,
            Notes = "Total"
        });

        var debtors = await _service.GetDebtorsAsync();

        Assert.Equal(2, debtors.Count); // Peter doesn't appear (zero balance)
        Assert.Equal(customer1.Id, debtors[0].CustomerId); // John has highest balance
        Assert.Equal(500m, debtors[0].DebtBalance);
        Assert.Equal(2, debtors[0].PendingCount); // Two unpaid pending payments
        Assert.Equal(customer2.Id, debtors[1].CustomerId);
        Assert.Equal(200m, debtors[1].DebtBalance);
    }

    [Fact]
    public async Task GetDebtorsAsync_ExcludesInactiveCustomers()
    {
        var customer1 = await CreateCustomerAsync("John", "11999991111");
        var customer2 = await CreateCustomerAsync("Mary", "11999992222", false); // Inactive

        var order1 = await CreateOrderAsync(customer1.Id);
        var order2 = await CreateOrderAsync(customer2.Id);

        await _service.CreateForOrderAsync(order1.Id, customer1.Id, 100m, "A");
        await _service.CreateForOrderAsync(order2.Id, customer2.Id, 200m, "B");

        var debtors = await _service.GetDebtorsAsync();

        Assert.Single(debtors);
        Assert.Equal(customer1.Id, debtors[0].CustomerId);
    }

    [Fact]
    public async Task GetDebtorsAsync_CustomerWithMultiplePendingPayments_SumsCorrectly()
    {
        var customer = await CreateCustomerAsync("John", "11999991111");

        var order1 = await CreateOrderAsync(customer.Id);
        var order2 = await CreateOrderAsync(customer.Id);
        var order3 = await CreateOrderAsync(customer.Id);

        await _service.CreateForOrderAsync(order1.Id, customer.Id, 100m, "A");
        await _service.CreateForOrderAsync(order2.Id, customer.Id, 200m, "B");
        await _service.CreateForOrderAsync(order3.Id, customer.Id, 50m, "C");

        var debtors = await _service.GetDebtorsAsync();

        Assert.Single(debtors);
        Assert.Equal(350m, debtors[0].DebtBalance);
        Assert.Equal(3, debtors[0].PendingCount);
    }

    #endregion

    #region Helpers

    private async Task<Customer> CreateCustomerAsync(string name = "Test Customer", string phone = "11999999999", bool isActive = true)
    {
        var customer = new Customer
        {
            Name = name,
            Phone = phone,
            IsActive = isActive
        };
        await _customerRepository.AddAsync(customer);
        return customer;
    }

    private async Task<Order> CreateOrderAsync(int customerId, decimal total = 100m)
    {
        var order = new Order
        {
            CustomerId = customerId,
            Status = OrderStatus.InPreparation,
            TotalAmount = total,
            OrderDate = DateTime.Now
        };
        await _orderRepository.AddAsync(order);
        return order;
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

    #endregion
}