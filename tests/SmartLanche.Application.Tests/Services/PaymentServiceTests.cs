using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Application.Services;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Tests.Services;

public class PaymentServiceTests
{
    private readonly FakeOrderRepository _orderRepository;
    private readonly FakePaymentRepository _paymentRepository;
    private readonly PaymentService _service;

    public PaymentServiceTests()
    {
        _orderRepository = new FakeOrderRepository();
        _paymentRepository = new FakePaymentRepository();

        _service = new PaymentService(_paymentRepository, _orderRepository);
    }

    #region ProcessPaymentAsync - Dinheiro

    [Fact]
    public async Task ProcessPaymentAsync_Dinheiro_WithValidTroco_ReturnsSuccess()
    {
        var order = await CreateOrderAsync(total: 50m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 100m,
            Installments = 1,
            Notes = "Teste dinheiro"
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.True(result.Success);
        Assert.NotNull(result.Payment);
        Assert.Equal(50m, result.Payment!.Change); // 100 - 50 = 50
        Assert.Equal(1, result.Payment.Installments);
        Assert.Equal(100m, result.Payment.InstallmentAmount); // 100 / 1 = 100
    }

    [Fact]
    public async Task ProcessPaymentAsync_Dinheiro_ExactAmount_ZeroTroco()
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
    public async Task ProcessPaymentAsync_Dinheiro_InsufficientAmount_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 100m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m, // Insuficiente
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("insufficient", result.ErrorMessage!);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Dinheiro_ZeroValorPago_ReturnsFailure()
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
        Assert.Contains("greater than zero", result.ErrorMessage!);
    }

    #endregion

    #region ProcessPaymentAsync - Cartão

    [Fact]
    public async Task ProcessPaymentAsync_Cartao_ExactAmount_ReturnsSuccess()
    {
        var order = await CreateOrderAsync(total: 75m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Installments = 3,
            Notes = "Cartão 3x"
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
    public async Task ProcessPaymentAsync_Cartao_WrongAmount_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 100m);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 90m, // Deve ser igual ao total
            Installments = 2,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("equal order total", result.ErrorMessage!);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Cartao_InvalidParcelas_Zero_ReturnsFailure()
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
        Assert.Contains("greater than or equal to 1", result.ErrorMessage!);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Cartao_InvalidParcelas_Exceeds12_ReturnsFailure()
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
        Assert.Contains("exceed 12", result.ErrorMessage!);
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
            AmountPaid = 45m, // Deve ser igual ao total
            Installments = 1,
            Notes = null
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.False(result.Success);
        Assert.Contains("equal order total", result.ErrorMessage!);
    }

    #endregion

    #region ProcessPaymentAsync - Fiado

    [Fact]
    public async Task ProcessPaymentAsync_Fiado_CreatesPendingPayment_ReturnsSuccess()
    {
        var customer = await CreateCustomerAsync();
        var order = await CreateOrderAsync(total: 200m, customerId: customer.Id);

        var request = new ProcessPaymentRequest
        {
            OrderId = order.Id,
            PaymentMethod = PaymentMethod.OnAccount,
            AmountPaid = 200m, // Não usado no fiado, mas requerido pelo DTO
            Installments = 1,
            Notes = "Fiado para cliente VIP"
        };

        var result = await _service.ProcessPaymentAsync(request);

        Assert.True(result.Success);
        Assert.NotNull(result.Payment);
        Assert.Equal(PaymentMethod.OnAccount, result.Payment!.PaymentMethod);
        Assert.Equal(0m, result.Payment.Change);
    }

    [Fact]
    public async Task ProcessPaymentAsync_Fiado_WithoutCustomer_AllowedAtServiceLevel()
    {
        // PaymentService não valida cliente para Fiado - essa validação é no OrderService.CloseWithPaymentAsync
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

        // PaymentService apenas processa o pagamento, não valida regras de negócio de Fiado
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
        Assert.Contains("does not exist", result.ErrorMessage!);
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
        Assert.Contains("Only orders in preparation or ready can receive payment", result.ErrorMessage!);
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
        Assert.Contains("Only orders in preparation or ready can receive payment", result.ErrorMessage!);
    }

    #endregion

    #region ReversePaymentAsync

    [Fact]
    public async Task ReversePaymentAsync_ValidPayment_ReturnsSuccess()
    {
        var order = await CreateOrderAsync(total: 50m);
        var payment = await CreatePaymentAsync(order.Id, PaymentMethod.Cash, 50m);

        var result = await _service.ReversePaymentAsync(payment.Id, "Erro no caixa");

        Assert.True(result.Success);
        Assert.NotNull(result.Payment);
        Assert.True(result.Payment!.IsReversed);
        Assert.Equal("Erro no caixa", result.Payment.ReversalReason);
        Assert.NotNull(result.Payment.ReversedAt);
    }

    [Fact]
    public async Task ReversePaymentAsync_AlreadyEstornado_ReturnsFailure()
    {
        var order = await CreateOrderAsync(total: 50m);
        var payment = await CreatePaymentAsync(order.Id, PaymentMethod.Cash, 50m);

        // Primeiro estorno
        await _service.ReversePaymentAsync(payment.Id, "Primeiro estorno");

        // Segundo estorno
        var result = await _service.ReversePaymentAsync(payment.Id, "Segundo estorno");

        Assert.False(result.Success);
        Assert.Contains("already been reversed", result.ErrorMessage!);
    }

    [Fact]
    public async Task ReversePaymentAsync_NonexistentPayment_ReturnsFailure()
    {
        var result = await _service.ReversePaymentAsync(999, "Teste");

        Assert.False(result.Success);
        Assert.Contains("not found", result.ErrorMessage!);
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

        await CreatePaymentAsync(order1.Id, PaymentMethod.Cash, 50m, "Cliente João");
        await CreatePaymentAsync(order2.Id, PaymentMethod.CreditCard, 75m, "Cliente Maria");

        var payments = await _service.GetAllAsync(new PaymentFilterRequest { SearchTerm = "João" });

        Assert.Single(payments);
        Assert.Equal("Cliente João", payments[0].Notes);
    }

    [Fact]
    public async Task GetAllAsync_WithDateRange_ReturnsFiltered()
    {
        var order1 = await CreateOrderAsync(total: 50m);
        var order2 = await CreateOrderAsync(total: 75m);

        await CreatePaymentAsync(order1.Id, PaymentMethod.Cash, 50m);
        await CreatePaymentAsync(order2.Id, PaymentMethod.CreditCard, 75m);

        // Filter by today (payments will have DataHora = DateTime.Now which is today)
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

        // Dinheiro pode pagar 50 (total 50) - troco 0
        await CreatePaymentAsync(order1.Id, PaymentMethod.Cash, 50m);
        // Cartão precisa ser igual ao total - mas order1 já fechou? Não, PaymentService não fecha pedido
        // Vamos usar outro pedido para o segundo pagamento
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

    private async Task<PaymentDto> CreatePaymentAsync(int orderId, PaymentMethod forma, decimal valorPago, string? obs = null, DateTime? date = null)
    {
        var request = new ProcessPaymentRequest
        {
            OrderId = orderId,
            PaymentMethod = forma,
            AmountPaid = valorPago,
            Installments = forma == PaymentMethod.CreditCard ? 2 : 1,
            Notes = obs
        };
        var result = await _service.ProcessPaymentAsync(request);
        return result.Payment!;
    }

    #endregion

    #region Fakes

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