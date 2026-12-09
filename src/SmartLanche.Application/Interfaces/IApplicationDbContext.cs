using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace SmartLanche.Application.Interfaces;

/// <summary>
/// Interface for the application DbContext to avoid circular dependency between Application and Infrastructure layers.
/// The Infrastructure layer implements this interface.
/// </summary>
public interface IApplicationDbContext : IDisposable
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    // Add any other DbContext methods needed by the Application layer
    DbSet<TEntity> Set<TEntity>() where TEntity : class;
}