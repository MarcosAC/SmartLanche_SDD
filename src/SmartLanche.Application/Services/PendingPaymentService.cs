using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class PendingPaymentService : IPendingPaymentService
{
    private readonly IPendingPaymentRepository _pendingPaymentRepository;
    private readonly IOrderRepository _orderRepository;
    private readonly ICustomerRepository _customerRepository;

    public PendingPaymentService(
        IPendingPaymentRepository pendingPaymentRepository,
        IOrderRepository orderRepository,
        ICustomerRepository customerRepository)
    {
        _pendingPaymentRepository = pendingPaymentRepository;
        _orderRepository = orderRepository;
        _customerRepository = customerRepository;
    }

    public async Task<RegisterPendingPaymentResult> RegisterPaymentAsync(RegisterPendingPaymentRequest request, CancellationToken cancellationToken = default)
    {
        var pendingPayment = await _pendingPaymentRepository.GetByIdTrackedAsync(request.PendingPaymentId, cancellationToken);

        if (pendingPayment is null)
        {
            return new RegisterPendingPaymentResult { Success = false, PendingPayment = null, ErrorMessage = "Pending payment not found." };
        }

        try
        {
            pendingPayment.RegisterPayment(request.Amount, request.PaymentMethod, request.Notes);

            await _pendingPaymentRepository.UpdateAsync(pendingPayment, cancellationToken);

            var dto = MapToDto(pendingPayment);

            return new RegisterPendingPaymentResult { Success = true, PendingPayment = dto, ErrorMessage = null };
        }
        catch (ArgumentException ex)
        {
            return new RegisterPendingPaymentResult { Success = false, PendingPayment = null, ErrorMessage = ex.Message };
        }
        catch (InvalidOperationException ex)
        {
            return new RegisterPendingPaymentResult { Success = false, PendingPayment = null, ErrorMessage = ex.Message };
        }
    }

    public async Task<PendingPaymentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var pendingPayment = await _pendingPaymentRepository.GetByIdAsync(id, cancellationToken);

        return pendingPayment is null ? null : MapToDto(pendingPayment);
    }

    public async Task<PendingPaymentDto?> GetByOrderIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var pendingPayment = await _pendingPaymentRepository.GetByOrderIdAsync(orderId, cancellationToken);

        return pendingPayment is null ? null : MapToDto(pendingPayment);
    }

    public async Task<IReadOnlyList<PendingPaymentDto>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken = default)
    {
        var pendingPayments = await _pendingPaymentRepository.GetByCustomerIdAsync(customerId, cancellationToken);

        return pendingPayments.Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<PendingPaymentDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var pendingPayments = await _pendingPaymentRepository.GetAllAsync(cancellationToken);

        return pendingPayments.Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<PendingPaymentDto>> GetByStatusAsync(PaymentStatus status, CancellationToken cancellationToken = default)
    {
        var pendingPayments = await _pendingPaymentRepository.GetByStatusAsync(status, cancellationToken);

        return pendingPayments.Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<PendingPaymentHistoryDto>> GetHistoryAsync(int pendingPaymentId, CancellationToken cancellationToken = default)
    {
        var pendingPayment = await _pendingPaymentRepository.GetByIdAsync(pendingPaymentId, cancellationToken);

        if (pendingPayment is null)
        {
            return [];
        }

        return pendingPayment.History
            .OrderByDescending(h => h.DateTime)
            .Select(h => new PendingPaymentHistoryDto
            {
                Id = h.Id,
                PendingPaymentId = h.PendingPaymentId,
                AmountPaid = h.AmountPaid,
                DateTime = h.DateTime,
                PaymentMethod = h.PaymentMethod,
                Notes = h.Notes
            })
            .ToList();
    }

    public async Task<PendingPaymentDto> CreateForOrderAsync(int orderId, int customerId, decimal amount, string? notes, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken);

        if (order is null)
        {
            throw new InvalidOperationException("The specified order does not exist.");
        }

        var customer = await _customerRepository.GetByIdAsync(customerId, cancellationToken);

        if (customer is null)
        {
            throw new InvalidOperationException("The specified customer does not exist.");
        }

        // Check if there's already a pending payment for this order
        var existing = await _pendingPaymentRepository.GetByOrderIdAsync(orderId, cancellationToken);

        if (existing is not null)
        {
            throw new InvalidOperationException("A pending payment already exists for this order.");
        }

        var pendingPayment = new PendingPayment
        {
            OrderId = orderId,
            CustomerId = customerId,
            OriginalAmount = amount,
            AmountPaid = 0m,
            DateTime = DateTime.Now,
            PaymentStatus = PaymentStatus.Unpaid,
            Notes = notes
        };

        await _pendingPaymentRepository.AddAsync(pendingPayment, cancellationToken);

        return MapToDto(pendingPayment);
    }

    private static PendingPaymentDto MapToDto(PendingPayment pp)
    {
        return new PendingPaymentDto
        {
            Id = pp.Id,
            CustomerId = pp.CustomerId,
            CustomerName = pp.Customer?.Name ?? string.Empty,
            OrderId = pp.OrderId,
            OriginalAmount = pp.OriginalAmount,
            AmountPaid = pp.AmountPaid,
            PendingBalance = pp.PendingBalance,
            DateTime = pp.DateTime,
            PaymentStatus = pp.PaymentStatus,
            PaymentDate = pp.PaymentDate,
            Notes = pp.Notes,
            History = pp.History
                .OrderByDescending(h => h.DateTime)
                .Select(h => new PendingPaymentHistoryDto
                {
                    Id = h.Id,
                    PendingPaymentId = h.PendingPaymentId,
                    AmountPaid = h.AmountPaid,
                    DateTime = h.DateTime,
                    PaymentMethod = h.PaymentMethod,
                    Notes = h.Notes
                })
                .ToList()
        };
    }

    public async Task<decimal> GetOutstandingBalanceAsync(int customerId, CancellationToken cancellationToken = default)
    {
        var pendingPayments = await _pendingPaymentRepository.GetByCustomerIdAsync(customerId, cancellationToken);

        return pendingPayments
            .Where(pp => pp.PaymentStatus == PaymentStatus.Unpaid)
            .Sum(pp => pp.PendingBalance);
    }

    public async Task<IReadOnlyList<DebtorDto>> GetDebtorsAsync(CancellationToken cancellationToken = default)
    {
        var allPending = await _pendingPaymentRepository.GetAllAsync(cancellationToken);

        var debtors = allPending
            .Where(pp => pp.PaymentStatus == PaymentStatus.Unpaid)
            .GroupBy(pp => pp.Customer)
            .Where(g => g.Key is not null && g.Key.IsActive)
            .Select(g => new DebtorDto
            {
                CustomerId = g.Key!.Id,
                CustomerName = g.Key.Name,
                CustomerPhone = g.Key.Phone,
                DebtBalance = g.Sum(pp => pp.PendingBalance),
                PendingCount = g.Count(),
                LastPendingDate = g.Max(pp => pp.DateTime)
            })
            .OrderByDescending(d => d.DebtBalance)
            .ToList();

        return debtors;
    }
}