using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;

namespace SmartLanche.Application.Services;

public class CustomerService : CrudServiceBase<Customer, CustomerDto, CreateCustomerRequest, UpdateCustomerRequest, ICustomerRepository>, ICustomerService
{
    private readonly IPendingPaymentRepository _pendingPaymentRepository;

    public CustomerService(IServiceScopeFactory scopeFactory, IPendingPaymentRepository pendingPaymentRepository)
        : base(scopeFactory)
    {
        _pendingPaymentRepository = pendingPaymentRepository ?? throw new ArgumentNullException(nameof(pendingPaymentRepository));
    }

    protected override string GetEntityName() => "Cliente";

    protected override async Task<IReadOnlyList<Customer>> GetAllEntitiesAsync(ICustomerRepository repository, bool? isActive, CancellationToken cancellationToken)
    {
        return await repository.GetAllAsync(isActive, cancellationToken);
    }

    protected override async Task<Customer?> GetEntityByIdAsync(ICustomerRepository repository, int id, CancellationToken cancellationToken)
    {
        return await repository.GetByIdAsync(id, cancellationToken);
    }

    protected override async Task AddEntityAsync(ICustomerRepository repository, Customer entity, CancellationToken cancellationToken)
    {
        await repository.AddAsync(entity, cancellationToken);
    }

    protected override async Task UpdateEntityAsync(ICustomerRepository repository, Customer entity, CancellationToken cancellationToken)
    {
        await repository.UpdateAsync(entity, cancellationToken);
    }

    protected override CustomerDto MapToDto(Customer entity)
    {
        return new CustomerDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Phone = entity.Phone,
            Notes = entity.Notes,
            CreditLimit = entity.CreditLimit,
            IsActive = entity.IsActive
        };
    }

    protected override async Task<Customer> CreateEntityAsync(ICustomerRepository repository, CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        return new Customer
        {
            Name = request.Name.Trim(),
            Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreditLimit = request.CreditLimit,
            IsActive = true
        };
    }

    protected override async Task UpdateEntityAsync(ICustomerRepository repository, Customer entity, UpdateCustomerRequest request, CancellationToken cancellationToken)
    {
        entity.Name = request.Name.Trim();
        entity.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
        entity.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        entity.CreditLimit = request.CreditLimit;
        entity.IsActive = request.IsActive;
    }

    protected override async Task ValidateCreateRequestAsync(CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        ValidateCustomerRequest(request.Name, request.Phone, request.Notes, request.CreditLimit);
        await Task.CompletedTask;
    }

    protected override async Task ValidateUpdateRequestAsync(UpdateCustomerRequest request, CancellationToken cancellationToken)
    {
        ValidateCustomerRequest(request.Name, request.Phone, request.Notes, request.CreditLimit);
        await Task.CompletedTask;
    }

    private static void ValidateCustomerRequest(string name, string? phone, string? notes, decimal creditLimit)
    {
        ValidationHelper.ValidateRequired(name, nameof(name), "nome do cliente");

        ValidationHelper.ValidateMaxLength(name.Trim(), 150, nameof(name), "nome do cliente");

        if (phone is not null)
        {
            ValidationHelper.ValidateMaxLength(phone, 20, nameof(phone), "telefone do cliente");
        }

        if (notes is not null)
        {
            ValidationHelper.ValidateMaxLength(notes, 500, nameof(notes), "observações do cliente");
        }

        ValidationHelper.ValidateNonNegative(creditLimit, nameof(creditLimit), "limite de crédito");
    }

    // Pending-orders specific
    public async Task<decimal> GetOutstandingBalanceAsync(int customerId, CancellationToken cancellationToken = default)
    {
        return await _pendingPaymentRepository.GetOutstandingBalanceAsync(customerId, cancellationToken);
    }

    public async Task<IReadOnlyList<DebtorDto>> GetDebtorsAsync(CancellationToken cancellationToken = default)
    {
        return await _pendingPaymentRepository.GetDebtorsAsync(cancellationToken);
    }
}