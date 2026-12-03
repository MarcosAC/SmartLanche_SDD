using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;

namespace SmartLanche.Application.Services;

public class PaymentService : ScopedServiceBase, IPaymentService
{
    public PaymentService(IServiceScopeFactory scopeFactory)
        : base(scopeFactory)
    {
    }

    private static ProcessPaymentResult ValidateOrderForPayment(Order? order, int orderId)
    {
        if (order is null)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "O pedido especificado não existe." };
        }

        if (order.Status != OrderStatus.InPreparation && order.Status != OrderStatus.Ready)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "Apenas pedidos em preparação ou prontos podem receber pagamento." };
        }

        return null!; // No error
    }

    private static ProcessPaymentResult ValidatePaymentForReversal(Payment? payment)
    {
        if (payment is null)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "Pagamento não encontrado." };
        }

        if (payment.IsReversed)
        {
            return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = "O pagamento já foi estornado." };
        }

        return null!; // No error
    }

    public async Task<ProcessPaymentResult> ProcessPaymentAsync(ProcessPaymentRequest request, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var paymentRepository = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();
            var orderRepository = scope.ServiceProvider.GetRequiredService<IOrderRepository>();

            var order = await orderRepository.GetByIdAsync(request.OrderId, ct);

            var validationError = ValidateOrderForPayment(order, request.OrderId);
            if (validationError != null)
            {
                return validationError;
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

                await paymentRepository.AddAsync(payment, ct);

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
        }, cancellationToken);
    }

    public async Task<PaymentDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var paymentRepository = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();

            var payment = await paymentRepository.GetByIdAsync(id, ct);

            return payment is null ? null : MapToDto(payment);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentDto>> GetByOrderIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var paymentRepository = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();

            var payments = await paymentRepository.GetByOrderIdAsync(orderId, ct);

            return payments.Select(MapToDto).ToList();
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<PaymentDto>> GetAllAsync(PaymentFilterRequest? filter = null, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var paymentRepository = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();

            var payments = await paymentRepository.GetAllAsync(filter, ct);

            return payments.Select(MapToDto).ToList();
        }, cancellationToken);
    }

    public async Task<ProcessPaymentResult> ReversePaymentAsync(int paymentId, string reason, CancellationToken cancellationToken = default)
    {
        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var paymentRepository = scope.ServiceProvider.GetRequiredService<IPaymentRepository>();

            var payment = await paymentRepository.GetByIdTrackedAsync(paymentId, ct);

            var validationError = ValidatePaymentForReversal(payment);
            if (validationError != null)
            {
                return validationError;
            }

            try
            {
                payment.Reverse(reason);

                await paymentRepository.UpdateAsync(payment, ct);

                var paymentDto = MapToDto(payment);

                return new ProcessPaymentResult { Success = true, Payment = paymentDto, ErrorMessage = null };
            }
            catch (InvalidOperationException ex)
            {
                return new ProcessPaymentResult { Success = false, Payment = null, ErrorMessage = ex.Message };
            }
        }, cancellationToken);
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