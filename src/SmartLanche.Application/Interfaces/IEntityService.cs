using SmartLanche.Domain.Entities;

namespace SmartLanche.Application.Interfaces;

/// <summary>
/// Interface for DTOs that have an Id and IsActive property.
/// Used for consistent entity DTO support in ViewModels and services.
/// Inherits from IEntity (which itself inherits from IEntityId).
/// </summary>
public interface IEntityDto : IEntity
{
}

public interface IEntityService<TDto>
    where TDto : class, IEntityDto
{
    Task<IReadOnlyList<TDto>> GetAllAsync(bool? isActive = null, CancellationToken cancellationToken = default);
    Task DeactivateAsync(int id, CancellationToken cancellationToken = default);
    Task ReactivateAsync(int id, CancellationToken cancellationToken = default);
}