using SmartLanche.Application.DTOs;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Interfaces;

public interface IPendingPaymentService
{
    Task<RegisterPendingPaymentResult> RegisterPaymentAsync(RegisterPendingPaymentRequest request, CancellationToken cancellationToken = default);
    Task<PendingPaymentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<PendingPaymentDto?> GetByOrderIdAsync(int orderId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PendingPaymentDto>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PendingPaymentDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PendingPaymentDto>> GetByStatusAsync(PaymentStatus status, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PendingPaymentHistoryDto>> GetHistoryAsync(int pendingPaymentId, CancellationToken cancellationToken = default);
    Task<PendingPaymentDto> CreateForOrderAsync(int orderId, int customerId, decimal amount, string? notes, CancellationToken cancellationToken = default);

    // Pending-orders specific
    Task<decimal> GetOutstandingBalanceAsync(int customerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DebtorDto>> GetDebtorsAsync(CancellationToken cancellationToken = default);
}