using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Domain.Enums;
using SmartLanche.Application.Tests.Fakes;

namespace SmartLanche.Application.Tests.Fakes;

public sealed class FakePendingPaymentRepository : FakeRepositoryBase<PendingPayment>, IPendingPaymentRepository
{
    private readonly FakeCustomerRepository _customerRepository;

    public FakePendingPaymentRepository(FakeCustomerRepository customerRepository)
    {
        _customerRepository = customerRepository;
    }

    public Task<PendingPayment?> GetByIdTrackedAsync(int id, CancellationToken cancellationToken = default)
        => GetByIdAsync(id, cancellationToken);

    public Task<PendingPayment?> GetByOrderIdAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var payment = _entities.Values.FirstOrDefault(p => p.OrderId == orderId);
        return Task.FromResult<PendingPayment?>(payment);
    }

    public Task<IReadOnlyList<PendingPayment>> GetByCustomerIdAsync(int customerId, CancellationToken cancellationToken = default)
    {
        var payments = _entities.Values.Where(p => p.CustomerId == customerId).ToList();
        return Task.FromResult<IReadOnlyList<PendingPayment>>(payments);
    }

    public Task<IReadOnlyList<PendingPayment>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<PendingPayment>>(_entities.Values.ToList());
    }

    public Task<IReadOnlyList<PendingPayment>> GetByStatusAsync(PaymentStatus status, CancellationToken cancellationToken = default)
    {
        var payments = _entities.Values.Where(p => p.PaymentStatus == status).ToList();
        return Task.FromResult<IReadOnlyList<PendingPayment>>(payments);
    }

    public Task<decimal> GetOutstandingBalanceAsync(int customerId, CancellationToken cancellationToken = default)
    {
        var sum = _entities.Values
            .Where(p => p.CustomerId == customerId && p.PaymentStatus == PaymentStatus.Unpaid)
            .Sum(p => p.PendingBalance);
        return Task.FromResult(sum);
    }

    public Task<IReadOnlyList<DebtorDto>> GetDebtorsAsync(CancellationToken cancellationToken = default)
    {
        var allPending = _entities.Values.ToList();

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

        return Task.FromResult<IReadOnlyList<DebtorDto>>(debtors);
    }

    public Task<PendingPayment> AddAsync(PendingPayment pendingPayment, CancellationToken cancellationToken = default)
    {
        var idProperty = typeof(PendingPayment).GetProperty("Id");
        if (idProperty != null && idProperty.CanWrite)
        {
            var currentId = (int?)idProperty.GetValue(pendingPayment);
            if (currentId == null || currentId == 0)
            {
                idProperty.SetValue(pendingPayment, _nextId++);
            }
        }

        // Set the Customer navigation property (using sync method to avoid deadlock)
        var customer = _customerRepository.GetById(pendingPayment.CustomerId);
        if (customer is not null)
        {
            pendingPayment.Customer = customer;
        }

        _entities.TryAdd(GetEntityId(pendingPayment), pendingPayment);
        return Task.FromResult(pendingPayment);
    }

    public Task UpdateAsync(PendingPayment pendingPayment, CancellationToken cancellationToken = default)
    {
        return base.UpdateAsync(pendingPayment, cancellationToken);
    }
}