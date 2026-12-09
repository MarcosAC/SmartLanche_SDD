using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.DTOs;

public class PaymentDto
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string? CustomerName { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal Change { get; set; }
    public int Installments { get; set; }
    public decimal InstallmentAmount { get; set; }
    public DateTime DateTime { get; set; }
    public string? Notes { get; set; }
    public bool IsReversed { get; set; }
    public DateTime? ReversedAt { get; set; }
    public string? ReversalReason { get; set; }
}

public class ProcessPaymentRequest
{
    public int OrderId { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public decimal AmountPaid { get; set; }
    public int Installments { get; set; }
    public string? Notes { get; set; }
}

public class ProcessPaymentResult
{
    public bool Success { get; set; }
    public PaymentDto? Payment { get; set; }
    public string? ErrorMessage { get; set; }
}

public class PendingPaymentDto
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public int OrderId { get; set; }
    public decimal OriginalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal PendingBalance { get; set; }
    public DateTime DateTime { get; set; }
    public PaymentStatus PaymentStatus { get; set; }
    public DateTime? PaymentDate { get; set; }
    public string? Notes { get; set; }
    public IReadOnlyList<PendingPaymentHistoryDto> History { get; set; } = Array.Empty<PendingPaymentHistoryDto>();
}

public class PendingPaymentHistoryDto
{
    public int Id { get; set; }
    public int PendingPaymentId { get; set; }
    public decimal AmountPaid { get; set; }
    public DateTime DateTime { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? Notes { get; set; }
}

public class RegisterPendingPaymentRequest
{
    public int PendingPaymentId { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public string? Notes { get; set; }
}

public class RegisterPendingPaymentResult
{
    public bool Success { get; set; }
    public PendingPaymentDto? PendingPayment { get; set; }
    public string? ErrorMessage { get; set; }
}

public class DebtorDto
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string? CustomerPhone { get; set; }
    public decimal DebtBalance { get; set; }
    public int PendingCount { get; set; }
    public DateTime? LastPendingDate { get; set; }
}

public class PaymentFilterRequest
{
    public string? SearchTerm { get; set; }
    public PaymentMethod? PaymentMethod { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
}