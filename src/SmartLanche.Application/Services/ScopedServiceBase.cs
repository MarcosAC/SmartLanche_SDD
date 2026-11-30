using Microsoft.Extensions.DependencyInjection;

namespace SmartLanche.Application.Services;

/// <summary>
/// Base class for services that operate within a DI scope.
/// Provides common functionality for executing operations with proper DbContext lifetime management.
/// All derived services create their own scope per operation to ensure isolation.
/// </summary>
public abstract class ScopedServiceBase
{
    private readonly IServiceScopeFactory _scopeFactory;

    protected ScopedServiceBase(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    }

    /// <summary>
    /// Executes an operation within a new scope, providing access to the full service provider.
    /// </summary>
    protected async Task<TResult> ExecuteInScopeAsync<TResult>(
        Func<IServiceScope, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        return await operation(scope, cancellationToken);
    }

    /// <summary>
    /// Executes an operation within a new scope, providing access to the full service provider (void return).
    /// </summary>
    protected async Task ExecuteInScopeAsync(
        Func<IServiceScope, CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        await operation(scope, cancellationToken);
    }
}