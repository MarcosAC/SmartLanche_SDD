using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.DTOs;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;

namespace SmartLanche.Application.Services;

public class ProductService : CrudServiceBase<Product, ProductDto, CreateProductRequest, UpdateProductRequest, IProductRepository>, IProductService
{
    private readonly IInventoryService _inventoryService;

    public ProductService(
        IServiceScopeFactory scopeFactory,
        IInventoryService inventoryService)
        : base(scopeFactory)
    {
        _inventoryService = inventoryService ?? throw new ArgumentNullException(nameof(inventoryService));
    }

    protected override string GetEntityName() => "Product";

    protected override async Task<IReadOnlyList<Product>> GetAllEntitiesAsync(IProductRepository repository, bool? isActive, CancellationToken cancellationToken)
    {
        return await repository.GetAllAsync(isActive, cancellationToken);
    }

    protected override async Task<Product?> GetEntityByIdAsync(IProductRepository repository, int id, CancellationToken cancellationToken)
    {
        return await repository.GetByIdAsync(id, cancellationToken);
    }

    protected override async Task AddEntityAsync(IProductRepository repository, Product entity, CancellationToken cancellationToken)
    {
        await repository.AddAsync(entity, cancellationToken);
    }

    protected override async Task UpdateEntityAsync(IProductRepository repository, Product entity, CancellationToken cancellationToken)
    {
        await repository.UpdateAsync(entity, cancellationToken);
    }

    protected override ProductDto MapToDto(Product entity)
    {
        return new ProductDto
        {
            Id = entity.Id,
            Name = entity.Name,
            CategoryId = entity.CategoryId,
            CategoryName = entity.Category?.Name ?? string.Empty,
            Price = entity.Price,
            IsCombo = entity.IsCombo,
            Description = entity.Description,
            IsActive = entity.IsActive
        };
    }

    protected override async Task<Product> CreateEntityAsync(IProductRepository repository, CreateProductRequest request, CancellationToken cancellationToken)
    {
        // This overload is not used - the real implementation is in CreateAsync below
        throw new NotSupportedException("Use CreateAsync with scope overload");
    }

    public override async Task<ProductDto> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateCreateRequestAsync(request, cancellationToken);

        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var repository = scope.ServiceProvider.GetRequiredService<IProductRepository>();
            var categoryRepository = scope.ServiceProvider.GetRequiredService<ICategoryRepository>();

            var category = await categoryRepository.GetByIdAsync(request.CategoryId, ct);

            if (category is null)
            {
                throw new InvalidOperationException("The specified category does not exist.");
            }

            if (!category.IsActive)
            {
                throw new InvalidOperationException("Não é permitido cadastrar um produto em uma categoria inativa.");
            }

            var product = new Product
            {
                Name = request.Name.Trim(),
                CategoryId = request.CategoryId,
                Category = category,
                Price = request.Price,
                IsCombo = request.IsCombo,
                Description = NormalizeDescription(request.Description),
                IsActive = true
            };

            await repository.AddAsync(product, ct);

            // Create InventoryItem if requested (now entity.Id is set)
            if (request.InventoryRequest is not null)
            {
                var inventoryRequest = new CreateInventoryItemRequest
                {
                    ProductId = product.Id,
                    Name = request.InventoryRequest.Name,
                    CurrentQuantity = request.InventoryRequest.CurrentQuantity,
                    MinQuantity = request.InventoryRequest.MinQuantity,
                    TotalReceivedQuantity = request.InventoryRequest.TotalReceivedQuantity,
                    UnitPrice = request.InventoryRequest.UnitPrice,
                    UnitOfMeasure = request.InventoryRequest.UnitOfMeasure,
                    Notes = request.InventoryRequest.Notes
                };
                await _inventoryService.CreateAsync(inventoryRequest, ct);
            }

            return MapToDto(product);
        }, cancellationToken);
    }

    protected override async Task UpdateEntityAsync(IProductRepository repository, Product entity, UpdateProductRequest request, CancellationToken cancellationToken)
    {
        // This overload is not used - the real implementation is in UpdateAsync below
        throw new NotSupportedException("Use UpdateAsync with scope overload");
    }

    public override async Task<ProductDto> UpdateAsync(UpdateProductRequest request, CancellationToken cancellationToken = default)
    {
        await ValidateUpdateRequestAsync(request, cancellationToken);

        return await ExecuteInScopeAsync(async (scope, ct) =>
        {
            var repository = scope.ServiceProvider.GetRequiredService<IProductRepository>();
            var categoryRepository = scope.ServiceProvider.GetRequiredService<ICategoryRepository>();

            var entity = await repository.GetByIdAsync(request.Id, ct);

            if (entity is null)
            {
                throw new InvalidOperationException($"{GetEntityName()} not found.");
            }

            var category = await categoryRepository.GetByIdAsync(request.CategoryId, ct);

            if (category is null)
            {
                throw new InvalidOperationException("The specified category does not exist.");
            }

            if (!category.IsActive)
            {
                throw new InvalidOperationException("Cannot move product to an inactive category.");
            }

            entity.Name = request.Name.Trim();
            entity.CategoryId = request.CategoryId;
            entity.Category = category;
            entity.Price = request.Price;
            entity.IsCombo = request.IsCombo;
            entity.Description = NormalizeDescription(request.Description);
            // Note: IsActive is not updated here - use Deactivate/Reactivate methods

            await repository.UpdateAsync(entity, ct);

            return MapToDto(entity);
        }, cancellationToken);
    }

    protected override async Task ValidateCreateRequestAsync(CreateProductRequest request, CancellationToken cancellationToken)
    {
        await ValidateProductRequestAsync(request.Name, request.Price, request.Description, cancellationToken);

        if (request.InventoryRequest is not null)
        {
            await ValidateInventoryRequestAsync(request.InventoryRequest, cancellationToken);
        }
    }

    protected override async Task ValidateUpdateRequestAsync(UpdateProductRequest request, CancellationToken cancellationToken)
    {
        await ValidateProductRequestAsync(request.Name, request.Price, request.Description, cancellationToken);
    }

    private static Task ValidateProductRequestAsync(string name, decimal price, string? description, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Product name is required.", nameof(name));
        }

        if (name.Trim().Length > 150)
        {
            throw new ArgumentException("Product name must be at most 150 characters.", nameof(name));
        }

        if (price < 0)
        {
            throw new ArgumentException("Product price cannot be negative.", nameof(price));
        }

        if (description is not null && description.Length > 500)
        {
            throw new ArgumentException("Product description must be at most 500 characters.", nameof(description));
        }

        return Task.CompletedTask;
    }

    private static Task ValidateInventoryRequestAsync(CreateInventoryItemRequest request, CancellationToken cancellationToken)
    {
        if (request.UnitPrice < 0)
        {
            throw new ArgumentException("Inventory item unit price cannot be negative.", nameof(request.UnitPrice));
        }

        if (request.MinQuantity < 0)
        {
            throw new ArgumentException("Inventory item minimum quantity cannot be negative.", nameof(request.MinQuantity));
        }

        return Task.CompletedTask;
    }

    private static string? NormalizeDescription(string? description)
    {
        return string.IsNullOrWhiteSpace(description)
            ? null
            : description.Trim();
    }
}