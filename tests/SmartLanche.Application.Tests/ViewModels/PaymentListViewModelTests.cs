using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Enums;
using SmartLanche.Presentation.ViewModels.Payments;
using Xunit;

namespace SmartLanche.Application.Tests.ViewModels;

public class PaymentListViewModelTests
{
    private readonly FakePaymentService _paymentService;
    private readonly FakeToastNotificationService _toastService;
    private readonly IServiceProvider _serviceProvider;
    private readonly PaymentListViewModel _viewModel;

    public PaymentListViewModelTests()
    {
        _paymentService = new FakePaymentService();
        _toastService = new FakeToastNotificationService();
        var services = new ServiceCollection();
        _serviceProvider = services.BuildServiceProvider();
        _viewModel = new PaymentListViewModel(_paymentService, _toastService);
    }

    [Fact]
    public async Task LoadAsync_LoadsPayments()
    {
        _paymentService.AddPayment(new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-1),
            Notes = "Teste",
            IsReversed = false
        });

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 2,
            OrderId = 101,
            CustomerName = "Cliente Teste 2",
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Change = 0m,
            Installments = 2,
            InstallmentAmount = 37.5m,
            DateTime = DateTime.Today,
            Notes = "Cartão",
            IsReversed = false
        });

        await _viewModel.LoadAsync();

        Assert.Equal(2, _viewModel.Items.Count);
    }

    [Fact]
    public async Task LoadAsync_WithPaymentMethodFilter_ReturnsFiltered()
    {
        _paymentService.AddPayment(new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-1),
            Notes = "Teste",
            IsReversed = false
        });

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 2,
            OrderId = 101,
            CustomerName = "Cliente Teste 2",
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Change = 0m,
            Installments = 2,
            InstallmentAmount = 37.5m,
            DateTime = DateTime.Today,
            Notes = "Cartão",
            IsReversed = false
        });

        _viewModel.SelectedPaymentMethod = PaymentMethod.Cash;
        await _viewModel.LoadAsync();

        Assert.Single(_viewModel.Items);
        Assert.Equal(PaymentMethod.Cash, _viewModel.Items[0].PaymentMethod);
    }

    [Fact]
    public async Task LoadAsync_WithStartDateFilter_ReturnsFiltered()
    {
        _paymentService.AddPayment(new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-5),
            Notes = "Antigo",
            IsReversed = false
        });

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 2,
            OrderId = 101,
            CustomerName = "Cliente Teste 2",
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Change = 0m,
            Installments = 2,
            InstallmentAmount = 37.5m,
            DateTime = DateTime.Today,
            Notes = "Hoje",
            IsReversed = false
        });

        _viewModel.DateFrom = DateTime.Today.AddDays(-1);
        await _viewModel.LoadAsync();

        Assert.Single(_viewModel.Items);
        Assert.Equal("Hoje", _viewModel.Items[0].Notes);
    }

    [Fact]
    public async Task LoadAsync_WithEndDateFilter_ReturnsFiltered()
    {
        _paymentService.AddPayment(new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-5),
            Notes = "Antigo",
            IsReversed = false
        });

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 2,
            OrderId = 101,
            CustomerName = "Cliente Teste 2",
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Change = 0m,
            Installments = 2,
            InstallmentAmount = 37.5m,
            DateTime = DateTime.Today,
            Notes = "Hoje",
            IsReversed = false
        });

        _viewModel.DateTo = DateTime.Today.AddDays(-2);
        await _viewModel.LoadAsync();

        Assert.Single(_viewModel.Items);
        Assert.Equal("Antigo", _viewModel.Items[0].Notes);
    }

    [Fact]
    public async Task SearchText_FiltersPaymentsByNotes()
    {
        _paymentService.AddPayment(new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-1),
            Notes = "Cliente João",
            IsReversed = false
        });

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 2,
            OrderId = 101,
            CustomerName = "Cliente Teste 2",
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Change = 0m,
            Installments = 2,
            InstallmentAmount = 37.5m,
            DateTime = DateTime.Today,
            Notes = "Cliente Maria",
            IsReversed = false
        });

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 3,
            OrderId = 102,
            CustomerName = "Cliente Teste 3",
            PaymentMethod = PaymentMethod.Pix,
            AmountPaid = 30m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 30m,
            DateTime = DateTime.Today,
            Notes = "Venda rápida",
            IsReversed = false
        });

        await _viewModel.LoadAsync();

        _viewModel.SearchText = "João";
        await Task.Delay(550); // Wait for debounce

        Assert.Single(_viewModel.Items);
        Assert.Equal("Cliente João", _viewModel.Items[0].Notes);
    }

    [Fact]
    public async Task SearchText_FiltersPaymentsByOrderId()
    {
        _paymentService.AddPayment(new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-1),
            Notes = "Teste",
            IsReversed = false
        });

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 2,
            OrderId = 101,
            CustomerName = "Cliente Teste 2",
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Change = 0m,
            Installments = 2,
            InstallmentAmount = 37.5m,
            DateTime = DateTime.Today,
            Notes = "Teste",
            IsReversed = false
        });

        await _viewModel.LoadAsync();

        _viewModel.SearchText = "101";
        await Task.Delay(550); // Wait for debounce

        Assert.Single(_viewModel.Items);
        Assert.Equal(101, _viewModel.Items[0].OrderId);
    }

    [Fact]
    public async Task TotalRecebido_CalculatesSumOfValorPago()
    {
        _paymentService.AddPayment(new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-1),
            Notes = "Teste",
            IsReversed = false
        });

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 2,
            OrderId = 101,
            CustomerName = "Cliente Teste 2",
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Change = 0m,
            Installments = 2,
            InstallmentAmount = 37.5m,
            DateTime = DateTime.Today,
            Notes = "Teste",
            IsReversed = false
        });

        await _viewModel.LoadAsync();

        Assert.Equal(125m, _viewModel.TotalRecebido);
    }

    [Fact]
    public async Task SelectedItem_PropertyChanged_Notifies()
    {
        var payment = new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-1),
            Notes = "Teste",
            IsReversed = false
        };

        bool notified = false;
        _viewModel.PropertyChanged += (sender, e) =>
        {
            if (e.PropertyName == nameof(PaymentListViewModel.SelectedItem))
                notified = true;
        };

        _viewModel.SelectedItem = payment;

        Assert.True(notified);
        Assert.Equal(payment, _viewModel.SelectedItem);
    }

    [Fact]
    public async Task IsLoading_FalseInitially()
    {
        Assert.False(_viewModel.IsLoading);
    }

    [Fact]
    public async Task RefreshCommand_ReloadsData()
    {
        _paymentService.AddPayment(new PaymentDto
        {
            Id = 1,
            OrderId = 100,
            CustomerName = "Cliente Teste",
            PaymentMethod = PaymentMethod.Cash,
            AmountPaid = 50m,
            Change = 0m,
            Installments = 1,
            InstallmentAmount = 50m,
            DateTime = DateTime.Today.AddDays(-1),
            Notes = "Teste",
            IsReversed = false
        });

        await _viewModel.LoadAsync();
        Assert.Single(_viewModel.Items);

        _paymentService.AddPayment(new PaymentDto
        {
            Id = 2,
            OrderId = 101,
            CustomerName = "Cliente Teste 2",
            PaymentMethod = PaymentMethod.CreditCard,
            AmountPaid = 75m,
            Change = 0m,
            Installments = 2,
            InstallmentAmount = 37.5m,
            DateTime = DateTime.Today,
            Notes = "Novo",
            IsReversed = false
        });

        _viewModel.RefreshCommand.Execute(null);
        await Task.Delay(100); // Allow async to complete

        Assert.Equal(2, _viewModel.Items.Count);
    }

    private sealed class FakePaymentService : IPaymentService
    {
        private readonly List<PaymentDto> _payments = [];
        private int _nextId = 1;

        public void AddPayment(PaymentDto payment)
        {
            var newPayment = new PaymentDto
            {
                Id = _nextId++,
                OrderId = payment.OrderId,
                CustomerName = payment.CustomerName,
                PaymentMethod = payment.PaymentMethod,
                AmountPaid = payment.AmountPaid,
                Change = payment.Change,
                Installments = payment.Installments,
                InstallmentAmount = payment.InstallmentAmount,
                DateTime = payment.DateTime,
                Notes = payment.Notes,
                IsReversed = payment.IsReversed,
                ReversedAt = payment.ReversedAt,
                ReversalReason = payment.ReversalReason
            };
            _payments.Add(newPayment);
        }

        public Task<ProcessPaymentResult> ProcessPaymentAsync(ProcessPaymentRequest request, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<PaymentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
            => Task.FromResult<PaymentDto?>(_payments.FirstOrDefault(p => p.Id == id));

        public Task<IReadOnlyList<PaymentDto>> GetByOrderIdAsync(int orderId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<PaymentDto>>(_payments.Where(p => p.OrderId == orderId).ToList());

        public Task<IReadOnlyList<PaymentDto>> GetAllAsync(PaymentFilterRequest? filter = null, CancellationToken cancellationToken = default)
        {
            IEnumerable<PaymentDto> query = _payments;

            if (filter is not null)
            {
                if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
                {
                    var term = filter.SearchTerm.Trim().ToLower();
                    query = query.Where(p =>
                        (p.Notes != null && p.Notes.ToLower().Contains(term)) ||
                        p.OrderId.ToString().Contains(term) ||
                        (p.CustomerName != null && p.CustomerName.ToLower().Contains(term)));
                }

                if (filter.PaymentMethod.HasValue)
                {
                    query = query.Where(p => p.PaymentMethod == filter.PaymentMethod.Value);
                }

                if (filter.StartDate.HasValue)
                {
                    query = query.Where(p => p.DateTime >= filter.StartDate.Value);
                }

                if (filter.EndDate.HasValue)
                {
                    query = query.Where(p => p.DateTime <= filter.EndDate.Value);
                }
            }

            return Task.FromResult<IReadOnlyList<PaymentDto>>(query.OrderByDescending(p => p.DateTime).ToList());
        }

        public Task<ProcessPaymentResult> ReversePaymentAsync(int paymentId, string reason, CancellationToken cancellationToken = default)
        {
            var payment = _payments.FirstOrDefault(p => p.Id == paymentId);
            if (payment != null)
            {
                return Task.FromResult(new ProcessPaymentResult { Success = true, Payment = payment, ErrorMessage = null });
            }
            return Task.FromResult(new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "Pagamento não encontrado." });
        }
    }

    private sealed class FakeToastNotificationService : SmartLanche.Presentation.Services.IToastNotificationService
    {
        public IReadOnlyList<SmartLanche.Presentation.Services.ToastItem> Toasts => [];
        public string? LastError { get; private set; }
        public string? LastSuccess { get; private set; }
        public string? LastWarning { get; private set; }
        public string? LastInfo { get; private set; }

        public void ShowError(string message) => LastError = message;
        public void ShowSuccess(string message) => LastSuccess = message;
        public void ShowWarning(string message) => LastWarning = message;
        public void ShowInfo(string message) => LastInfo = message;
    }
}