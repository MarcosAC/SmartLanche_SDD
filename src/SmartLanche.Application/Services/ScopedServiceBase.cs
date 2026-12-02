using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.Interfaces;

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
    /// Commits all changes at the end of the scope for atomicity.
    /// </summary>
    protected async Task<TResult> ExecuteInScopeAsync<TResult>(
        Func<IServiceScope, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        try
        {
            var result = await operation(scope, cancellationToken);
            await CommitChangesAsync(scope, cancellationToken);
            return result;
        }
        catch
        {
            // Changes are automatically rolled back when scope is disposed
            throw;
        }
    }

    /// <summary>
    /// Executes an operation within a new scope, providing access to the full service provider (void return).
    /// Commits all changes at the end of the scope for atomicity.
    /// </summary>
    protected async Task ExecuteInScopeAsync(
        Func<IServiceScope, CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        try
        {
            await operation(scope, cancellationToken);
            await CommitChangesAsync(scope, cancellationToken);
        }
        catch
        {
            // Changes are automatically rolled back when scope is disposed
            throw;
        }
    }

    /// <summary>
    /// Commits all pending changes in the current scope's DbContext.
    /// </summary>
    private static async Task CommitChangesAsync(IServiceScope scope, CancellationToken cancellationToken)
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}