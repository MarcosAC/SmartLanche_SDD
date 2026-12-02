using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class PendingPaymentService : ScopedServiceBase, IPendingPaymentService
{
    public PendingPaymentService(IServiceScopeFactory scopeFactory)
        : base(scopeFactory)
    {
    }

    public async Task<RegisterPendingPaymentResult> RegisterPaymentAsync(RegisterPendingPaymentRequest request, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var pendingPayment = await pendingPaymentRepository.GetByIdTrackedAsync(request.PendingPaymentId, ct);

            if (pendingPayment is null)
            {
                return new RegisterPendingPaymentResult { Success = false, PendingPayment = null, ErrorMessage = "Pagamento pendente não encontrado." };
            }

            try
            {
                pendingPayment.RegisterPayment(request.Amount, request.PaymentMethod, request.Notes);

                await pendingPaymentRepository.UpdateAsync(pendingPayment, ct);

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
        }, cancellationToken);
    }

    public async Task<PendingPaymentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var pendingPayment = await pendingPaymentRepository.GetByIdAsync(id, ct);

            return pendingPayment is null ? null : MapToDto(pendingPayment);
        }, cancellationToken);
    }

    public async Task<PendingPaymentDto?> GetByOrderIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var pendingPayment = await pendingPaymentRepository.GetByOrderIdAsync(orderId, ct);

            return pendingPayment is null ? null : MapToDto(pendingPayment);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PendingPaymentDto>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var pendingPayments = await pendingPaymentRepository.GetByCustomerIdAsync(customerId, ct);

            return pendingPayments.Select(MapToDto).ToList();
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PendingPaymentDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var pendingPayments = await pendingPaymentRepository.GetAllAsync(ct);

            return pendingPayments.Select(MapToDto).ToList();
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PendingPaymentDto>> GetByStatusAsync(PaymentStatus status, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var pendingPayments = await pendingPaymentRepository.GetByStatusAsync(status, ct);

            return pendingPayments.Select(MapToDto).ToList();
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PendingPaymentHistoryDto>> GetHistoryAsync(int pendingPaymentId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var pendingPayment = await pendingPaymentRepository.GetByIdAsync(pendingPaymentId, ct);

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
        }, cancellationToken);
    }

    public async Task<PendingPaymentDto> CreateForOrderAsync(int orderId, int customerId, decimal amount, string? notes, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();
            var customerRepository = scope.ServiceProvider.GetRequiredService<ICustomerRepository>();

            var order = await orderRepository.GetByIdAsync(orderId, ct);

            if (order is null)
            {
                throw new InvalidOperationException("O pedido especificado não existe.");
            }

            var customer = await customerRepository.GetByIdAsync(customerId, ct);

            if (customer is null)
            {
                throw new InvalidOperationException("O cliente especificado não existe.");
            }

            // Check if there's already a pending payment for this order
            var existing = await pendingPaymentRepository.GetByOrderIdAsync(orderId, ct);

            if (existing is not null)
            {
                throw new InvalidOperationException("Já existe um pagamento pendente para este pedido.");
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

            await pendingPaymentRepository.AddAsync(pendingPayment, ct);

            return MapToDto(pendingPayment);
        }, cancellationToken);
    }

    public async Task<decimal> GetOutstandingBalanceAsync(int customerId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var pendingPayments = await pendingPaymentRepository.GetByCustomerIdAsync(customerId, ct);

            return pendingPayments
                .Where(pp => pp.PaymentStatus == PaymentStatus.Unpaid)
                .Sum(pp => pp.PendingBalance);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<DebtorDto>> GetDebtorsAsync(CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var pendingPaymentRepository = scope.ServiceProvider.GetRequiredService<IPendingPaymentRepository>();

            var allPending = await pendingPaymentRepository.GetAllAsync(ct);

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
        }, cancellationToken);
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
}