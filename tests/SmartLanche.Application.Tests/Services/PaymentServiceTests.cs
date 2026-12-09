using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Application.Services;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Tests.Services;

public class PaymentServiceTests
{
    private readonly FakeOrderRepository _orderRepository = new();
    private readonly FakePaymentRepository _paymentRepository = new();
    private readonly PaymentService _service;

    public PaymentServiceTests()
    {
        // Create a test scope factory that provides our fake repositories
        var services = new ServiceCollection();
        services.AddSingleton<IOrderRepository>(_orderRepository);
        services.AddSingleton<IPaymentRepository>(_paymentRepository);
        services.AddSingleton<IApplicationDbContext>(new FakeApplicationDbContext());
        var serviceProvider = services.BuildServiceProvider();

        var scopeFactory = new TestServiceScopeFactory(serviceProvider);
        _service = new PaymentService(scopeFactory);
    }

    #region ProcessPaymentAsync - Cash

    [Fact]
    public async Task ProcessPaymentAsync_Cash_WithValidChange_ReturnsSuccess()
    {
        var order = await CreateOrderAsync(total: 50m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 100m,
            Installments = 1,
            Notes = "Test cash"
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.True(result.Success);
        Assert.NotNull(result.Payment);
        Assert.Equal(50m, result.Payment!.Change); // 100 - 50 = 50
        Assert.Equal(1, result.Payment.Installments);
        Assert.Equal(100m, result.Payment.InstallmentAmount); // 100 / 1 = 100
    }

    [Fact]
    public async Task ProcessPaymentAsync_Cash_ExactAmount_ZeroChange()
    {
        var order = await CreateOrderAsync(total: 50m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.True(result.Success);
        Assert.Equal(0m, result.Payment!.Change);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Cash_InsufficientAmount_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 100m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m, // Insufficient
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("insuficiente", result.ErrorMessage!);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Cash_ZeroAmountPaid_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 50m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 0m,
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("maior que zero", result.ErrorMessage!);
    }

    #endregion

    #region ProcessPaymentAsync - Card

    [Fact]
    public async Task ProcessPaymentAsync_Card_ExactAmount_ReturnsSuccess()
    {
        var order = await CreateOrderAsync(total: 75m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Installments = 3,
            Notes = "Card 3x"
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.True(result.Success);
        Assert.NotNull(result.Payment);
        Assert.Equal(PaymentMethod.CreditCard, result.Payment!.PaymentMethod);
        Assert.Equal(3, result.Payment.Installments);
        Assert.Equal(25m, result.Payment.InstallmentAmount);
        Assert.Equal(0m, result.Payment.Change);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Card_WrongAmount_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 100m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 90m, // Must equal total
            Installments = 2,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("igual ao total do pedido", result.ErrorMessage!);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Card_InvalidInstallments_Zero_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 50m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 50m,
            Installments = 0,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("maior ou igual a 1", result.ErrorMessage!);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Card_InvalidInstallments_Exceeds12_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 50m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 50m,
            Installments = 13,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("exceder 12", result.ErrorMessage!);
    }

    #endregion

    #region ProcessPaymentAsync - Pix

    [Fact]
    public async Task ProcessPaymentAsync_Pix_ExactAmount_ReturnsSuccess()
    {
        var order = await CreateOrderAsync(total: 30m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Pix,
            AmountPaid = 30m,
            Installments = 1,
            Notes = "PIX"
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.True(result.Success);
        Assert.NotNull(result.Payment);
        Assert.Equal(PaymentMethod.Pix, result.Payment!.PaymentMethod);
        Assert.Equal(1, result.Payment.Installments);
        Assert.Equal(30m, result.Payment.InstallmentAmount);
        Assert.Equal(0m, result.Payment.Change);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Pix_WrongAmount_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 50m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Pix,
            AmountPaid = 45m, // Must equal total
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("igual ao total do pedido", result.ErrorMessage!);
    }

    #endregion

    #region ProcessPaymentAsync - OnAccount

    [Fact]
    public async Task ProcessPaymentAsync_OnAccount_CreatesPendingPayment_ReturnsSuccess()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(total: 200m, customerId: customer.Id);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.OnAccount,
            AmountPaid = 200m, // Not used for OnAccount, but required by DTO
            Installments = 1,
            Notes = "On account for VIP customer"
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.True(result.Success);
        Assert.NotNull(result.Payment);
        Assert.Equal(PaymentMethod.OnAccount, result.Payment!.PaymentMethod);
        Assert.Equal(0m, result.Payment.Change);
    }

    [Fact]
    public async Task ProcessPaymentAsync_OnAccount_WithoutCustomer_AllowedAtServiceLevel()
    {
        // PaymentService doesn't validate customer for OnAccount - that validation is in OrderService.CloseWithPaymentAsync
        var order = await CreateOrderAsync(total: 200m, customerId: null);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.OnAccount,
            AmountPaid = 200m,
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        // PaymentService just processes the payment, doesn't validate OnAccount business rules
        Assert.True(result.Success);
        Assert.Equal(PaymentMethod.OnAccount, result.Payment!.PaymentMethod);
    }

    #endregion

    #region ProcessPaymentAsync - General Validations

    [Fact]
    public async Task ProcessPaymentAsync_NonexistentOrder_ReturnsFailure()
    {
        var request = new ProcessPaymentRequest
        {
            OrderId = 999,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("não existe", result.ErrorMessage!);
    }

    [Fact]
    public async Task ProcessPaymentAsync_FinalizedOrder_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 50m);
        order.Status = OrderStatus.Completed;
        await _orderRepository.UpdateAsync(order);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("Apenas pedidos em preparação ou prontos podem receber pagamento", result.ErrorMessage!);
    }

    [Fact]
    public async Task ProcessPaymentAsync_CancelledOrder_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 50m);
        order.Status = OrderStatus.Cancelled;
        await _orderRepository.UpdateAsync(order);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("Apenas pedidos em preparação ou prontos podem receber pagamento", result.ErrorMessage!);
    }

    #endregion

    #region ReversePaymentAsync

    [Fact]
    public async Task ReversePaymentAsync_ValidPayment_ReturnsSuccess()
    {
        var order = await CreateOrderAsync(total: 50m);
        var payment = await CreatePaymentAsync(order.Id, PaymentMethod.Cash, 50m);

        var result = await _service.ReversePaymentAsync(payment.Id, "Cashier error");

        Assert.True(result.Success);
        Assert.NotNull(result.Payment);
        Assert.True(result.Payment!.IsReversed);
        Assert.Equal("Cashier error", result.Payment.ReversalReason);
        Assert.NotNull(result.Payment.ReversedAt);
    }

    [Fact]
    public async Task ReversePaymentAsync_AlreadyReversed_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 50m);
        var payment = await CreatePaymentAsync(order.Id, PaymentMethod.Cash, 50m);

        // First reversal
        await _service.ReversePaymentAsync(payment.Id, "First reversal");

        // Second reversal
        var result = await _service.ReversePaymentAsync(payment.Id, "Second reversal");

        Assert.False(result.Success);
        Assert.Contains("já foi estornado", result.ErrorMessage!);
    }

    [Fact]
    public async Task ReversePaymentAsync_NonexistentPayment_ReturnsFailure()
    {
        var result = await _service.ReversePaymentAsync(999, "Test");

        Assert.False(result.Success);
        Assert.Contains("não encontrado", result.ErrorMessage!);
    }

    #endregion

    #region GetAllAsync

    [Fact]
    public async Task GetAllAsync_ReturnsAllPayments()
    {
        var order1 = await CreateOrderAsync(total: 50m);
        var order2 = await CreateOrderAsync(total: 75m);

        await CreatePaymentAsync(order1.Id, PaymentMethod.Cash, 50m);
        await CreatePaymentAsync(order2.Id, PaymentMethod.CreditCard, 75m);

        var payments = await _service.GetAllAsync();

        Assert.Equal(2, payments.Count);
    }

    [Fact]
    public async Task GetAllAsync_WithPaymentMethodFilter_ReturnsFiltered()
    {
        var order1 = await CreateOrderAsync(total: 50m);
        var order2 = await CreateOrderAsync(total: 75m);

        await CreatePaymentAsync(order1.Id, PaymentMethod.Cash, 50m);
        await CreatePaymentAsync(order2.Id, PaymentMethod.CreditCard, 75m);

        var payments = await _service.GetAllAsync(new PaymentFilterRequest { PaymentMethod = PaymentMethod.Cash });

        Assert.Single(payments);
        Assert.Equal(PaymentMethod.Cash, payments[0].PaymentMethod);
    }

    [Fact]
    public async Task GetAllAsync_WithSearchTerm_FiltersByNotes()
    {
        var order1 = await CreateOrderAsync(total: 50m);
        var order2 = await CreateOrderAsync(total: 75m);

        await CreatePaymentAsync(order1.Id, PaymentMethod.Cash, 50m, "Customer John");
        await CreatePaymentAsync(order2.Id, PaymentMethod.CreditCard, 75m, "Customer Mary");

        var payments = await _service.GetAllAsync(new PaymentFilterRequest { SearchTerm = "John" });

        Assert.Single(payments);
        Assert.Equal("Customer John", payments[0].Notes);
    }

    [Fact]
    public async Task GetAllAsync_WithDateRange_ReturnsFiltered()
    {
        var order1 = await CreateOrderAsync(total: 50m);
        var order2 = await CreateOrderAsync(total: 75m);

        await CreatePaymentAsync(order1.Id, PaymentMethod.Cash, 50m);
        await CreatePaymentAsync(order2.Id, PaymentMethod.CreditCard, 75m);

        // Filter by today (payments will have DateTime = DateTime.Now which is today)
        var payments = await _service.GetAllAsync(new PaymentFilterRequest
        {
            StartDate = DateTime.Today,
            EndDate = DateTime.Today.AddDays(1)
        });

        Assert.Equal(2, payments.Count);
    }

    #endregion

    #region GetByIdAsync / GetByOrderIdAsync

    [Fact]
    public async Task GetByIdAsync_ExistingPayment_ReturnsPayment()
    {
        var order = await CreateOrderAsync(total: 50m);
        var payment = await CreatePaymentAsync(order.Id, PaymentMethod.Cash, 50m);

        var result = await _service.GetByIdAsync(payment.Id);

        Assert.NotNull(result);
        Assert.Equal(payment.Id, result!.Id);
        Assert.Equal(50m, result.AmountPaid);
    }

    [Fact]
    public async Task GetByIdAsync_NonexistentPayment_ReturnsNull()
    {
        var result = await _service.GetByIdAsync(999);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetByOrderIdAsync_ReturnsPaymentsForOrder()
    {
        var order1 = await CreateOrderAsync(total: 50m);
        var order2 = await CreateOrderAsync(total: 75m);

        // Cash can pay 50 (total 50) - change 0
        await CreatePaymentAsync(order1.Id, PaymentMethod.Cash, 50m);
        // Card needs to equal total - but order1 already closed? No, PaymentService doesn't close order
        // Let's use another order for the second payment
        var order3 = await CreateOrderAsync(total: 25m);
        await CreatePaymentAsync(order3.Id, PaymentMethod.Pix, 25m);
        await CreatePaymentAsync(order2.Id, PaymentMethod.CreditCard, 75m);

        var payments = await _service.GetByOrderIdAsync(order1.Id);

        Assert.Single(payments);
        Assert.Equal(order1.Id, payments[0].OrderId);
    }

    #endregion

    #region Helpers

    private async Task<Customer> CreateCustomerAsync(string name = "Test Customer", bool isActive = true)
    {
        var customer = new Customer
        {
            Name = name,
            Phone = "11999999999",
            IsActive = isActive
        };
        await _orderRepository.AddCustomerAsync(customer);
        return customer;
    }

    private async Task<Order> CreateOrderAsync(decimal total, int? customerId = null, DateTime? date = null)
    {
        var order = new Order
        {
            CustomerId = customerId,
            Status = OrderStatus.InPreparation,
            TotalAmount = total,
            OrderDate = date ?? DateTime.Now
        };
        await _orderRepository.AddAsync(order);
        return order;
    }

    private async Task<PaymentDto> CreatePaymentAsync(int orderId, PaymentMethod method, decimal amountPaid, string? notes = null, DateTime? date = null)
    {
        var request = new ProcessPaymentRequest
        {
            OrderId = orderId,
            PaymentMethod = method,
            AmountPaid = amountPaid,
            Installments = method == PaymentMethod.CreditCard ? 2 : 1,
            Notes = notes
        };
        var result = await _service.ProcessPaymentAsync(request);
        return result.Payment!;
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

    private sealed class FakeOrderRepository : IOrderRepository
    {
        private readonly List<Order> _orders = [];
        private readonly List<Customer> _customers = [];
        private int _nextOrderId = 1;
        private int _nextCustomerId = 1;
        public Order? LastRetrievedOrder { get; private set; }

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
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.ToLower();
                query = query.Where(o => o.Id.ToString().Contains(term) ||
                    (o.Customer != null && o.Customer.Name.ToLower().Contains(term)) ||
                    o.Status.ToString().ToLower().Contains(term));
            }

            if (excludeCancelled)
                query = query.Where(o => o.Status != OrderStatus.Cancelled);

            return Task.FromResult<IReadOnlyList<Order>>(query.OrderByDescending(o => o.OrderDate).ToList());
        }

        public Task<Order?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        {
            LastRetrievedOrder = _orders.FirstOrDefault(o => o.Id == id);
            return Task.FromResult<Order?>(LastRetrievedOrder);
        }

        public Task<Order?> GetByIdTrackedAsync(int id, CancellationToken cancellationToken = default)
        {
            LastRetrievedOrder = _orders.FirstOrDefault(o => o.Id == id);
            return Task.FromResult<Order?>(LastRetrievedOrder);
        }

        public Task AddAsync(Order order, CancellationToken cancellationToken = default)
        {
            order.Id = _nextOrderId++;
            if (order.CustomerId.HasValue)
            {
                order.Customer = _customers.FirstOrDefault(c => c.Id == order.CustomerId.Value);
            }
            _orders.Add(order);
            return Task.CompletedTask;
        }

        public Task UpdateAsync(Order order, CancellationToken cancellationToken = default)
        {
            var index = _orders.FindIndex(o => o.Id == order.Id);
            if (index >= 0)
                _orders[index] = order;
            return Task.CompletedTask;
        }

        public Task<Order?> GetOpenOrderAsync(int? customerId = null, CancellationToken cancellationToken = default)
        {
            var query = _orders.Where(o => o.Status == OrderStatus.InPreparation);
            if (customerId.HasValue)
                query = query.Where(o => o.CustomerId == customerId.Value);
            return Task.FromResult<Order?>(query.OrderByDescending(o => o.OrderDate).FirstOrDefault());
        }

        public Task<bool> ExistsOpenOrderForCustomerAsync(int customerId, CancellationToken cancellationToken = default)
            => Task.FromResult(_orders.Any(o => o.CustomerId == customerId && o.Status == OrderStatus.InPreparation));

        public Task<IReadOnlyList<OrderItem>> GetItemsByOrderAsync(int orderId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<OrderItem>>([]);

        public Task DeleteAsync(Order order, CancellationToken cancellationToken = default)
        {
            _orders.RemoveAll(o => o.Id == order.Id);
            return Task.CompletedTask;
        }

        public Task AddCustomerAsync(Customer customer, CancellationToken cancellationToken = default)
        {
            customer.Id = _nextCustomerId++;
            _customers.Add(customer);
            return Task.CompletedTask;
        }

        public Task<Customer?> GetCustomerByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Customer?>(_customers.FirstOrDefault(c => c.Id == id));
    }

    private sealed class FakePaymentRepository : IPaymentRepository
    {
        private readonly List<Payment> _payments = [];
        private int _nextId = 1;

        public Task<Payment?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Payment?>(_payments.FirstOrDefault(p => p.Id == id));

        public Task<Payment?> GetByIdTrackedAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<Payment?>(_payments.FirstOrDefault(p => p.Id == id));

        public Task<IReadOnlyList<Payment>> GetByOrderIdAsync(int orderId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Payment>>(_payments.Where(p => p.OrderId == orderId).ToList());

        public Task<IReadOnlyList<Payment>> GetAllAsync(PaymentFilterRequest? filter = null, CancellationToken cancellationToken = default)
        {
            IEnumerable<Payment> query = _payments;

            if (filter is not null)
            {
                if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
                {
                    var term = filter.SearchTerm.Trim().ToLower();
                    query = query.Where(p =>
                        (p.Notes != null && p.Notes.ToLower().Contains(term)) ||
                        p.OrderId.ToString().Contains(term));
                }

                if (filter.PaymentMethod.HasValue)
                    query = query.Where(p => p.PaymentMethod == filter.PaymentMethod.Value);

                if (filter.StartDate.HasValue)
                    query = query.Where(p => p.DateTime >= filter.StartDate.Value);

                if (filter.EndDate.HasValue)
                    query = query.Where(p => p.DateTime <= filter.EndDate.Value);
            }

            return Task.FromResult<IReadOnlyList<Payment>>(query.OrderByDescending(p => p.DateTime).ToList());
        }

        public Task<Payment> AddAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            payment.Id = _nextId++;
            _payments.Add(payment);
            return Task.FromResult(payment);
        }

        public Task UpdateAsync(Payment payment, CancellationToken cancellationToken = default)
        {
            var index = _payments.FindIndex(p => p.Id == payment.Id);
            if (index >= 0)
                _payments[index] = payment;
            return Task.CompletedTask;
        }
    }

    #endregion
}