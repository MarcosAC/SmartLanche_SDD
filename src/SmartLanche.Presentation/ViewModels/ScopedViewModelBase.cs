using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using SmartLanche.Application.Interfaces;

namespace SmartLanche.Presentation.ViewModels;

/// <summary>
/// Base class for ViewModels that need to execute operations in their own DI scope.
/// This ensures each operation gets a fresh DbContext, avoiding concurrency issues
/// and stale data from the long-lived application scope.
/// </summary>
public abstract class ScopedViewModelBase : ViewModelBase
{
    private readonly IServiceScopeFactory _scopeFactory;

    protected ScopedViewModelBase(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    }

    /// <summary>
    /// Executes an operation within a new DI scope, providing access to scoped services.
    /// The scope's DbContext is saved at the end for atomicity.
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
    /// Executes an operation within a new DI scope (void return).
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
            throw;
        }
    }

    /// <summary>
    /// Executes an operation with loading state management within a new scope.
    /// </summary>
    protected async Task ExecuteWithLoadingInScopeAsync(
        Func<IServiceScope, CancellationToken, Task> operation,
        CancellationToken cancellationToken = default)
    {
        if (IsLoading)
            return;

        try
        {
            IsLoading = true;
            ClearMessages();
            await ExecuteInScopeAsync(operation, cancellationToken);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Executes an operation with loading state management within a new scope (with result).
    /// </summary>
    protected async Task<TResult> ExecuteWithLoadingInScopeAsync<TResult>(
        Func<IServiceScope, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        if (IsLoading)
            return default!;

        try
        {
            IsLoading = true;
            ClearMessages();
            return await ExecuteInScopeAsync(operation, cancellationToken);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            return default!;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static async Task CommitChangesAsync(IServiceScope scope, CancellationToken cancellationToken)
    {
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}