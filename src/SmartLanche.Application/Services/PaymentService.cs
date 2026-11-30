using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class PaymentService : IPaymentService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IOrderRepository _orderRepository;

    public PaymentService(
        IPaymentRepository paymentRepository,
        IOrderRepository orderRepository)
    {
        _paymentRepository = paymentRepository;
        _orderRepository = orderRepository;
    }

    public async Task<ProcessPaymentResult> ProcessPaymentAsync(ProcessPaymentRequest request, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdAsync(request.OrderId, cancellationToken);

        if (order is null)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "The specified order does not exist." };
        }

        if (order.Status != OrderStatus.InPreparation && order.Status != OrderStatus.Ready)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "Only orders in preparation or ready can receive payment." };
        }

        try
        {
            var payment = new Payment
            {
                OrderId = request.OrderId,
                PaymentMethod = request.PaymentMethod,
                AmountPaid = request.AmountPaid,
                Installments = request.Installments,
                Notes = request.Notes
            };

            payment.Validate(order.TotalAmount);

            await _paymentRepository.AddAsync(payment, cancellationToken);

            var paymentDto = MapToDto(payment);

            return new ProcessPaymentResult { Success = true, Payment = paymentDto, ErrorMessage = null };
        }
        catch (ArgumentException ex)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = ex.Message };
        }
        catch (InvalidOperationException ex)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = ex.Message };
        }
    }

    public async Task<PaymentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        var payment = await _paymentRepository.GetByIdAsync(id, cancellationToken);

        return payment is null ? null : MapToDto(payment);
    }

    public async Task<IReadOnlyList<PaymentDto>> GetByOrderIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var payments = await _paymentRepository.GetByOrderIdAsync(orderId, cancellationToken);

        return payments.Select(MapToDto).ToList();
    }

    public async Task<IReadOnlyList<PaymentDto>> GetAllAsync(PaymentFilterRequest? filter = null, CancellationToken cancellationToken = default)
    {
        var payments = await _paymentRepository.GetAllAsync(filter, cancellationToken);

        return payments.Select(MapToDto).ToList();
    }

    public async Task<ProcessPaymentResult> ReversePaymentAsync(int paymentId, string reason, CancellationToken cancellationToken = default)
    {
        var payment = await _paymentRepository.GetByIdTrackedAsync(paymentId, cancellationToken);

        if (payment is null)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "Payment not found." };
        }

        if (payment.IsReversed)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "Payment has already been reversed." };
        }

        try
        {
            payment.Reverse(reason);

            await _paymentRepository.UpdateAsync(payment, cancellationToken);

            var paymentDto = MapToDto(payment);

            return new ProcessPaymentResult { Success = true, Payment = paymentDto, ErrorMessage = null };
        }
        catch (InvalidOperationException ex)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = ex.Message };
        }
    }

    private static PaymentDto MapToDto(Payment payment)
    {
        return new PaymentDto
        {
            Id = payment.Id,
            OrderId = payment.OrderId,
            CustomerName = payment.Order?.Customer?.Name,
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
    }
}