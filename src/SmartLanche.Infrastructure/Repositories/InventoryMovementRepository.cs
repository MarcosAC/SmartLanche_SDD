using Microsoft.EntityFrameworkCore;
using SmartLanche.Application.Interfaces;
using SmartLanche.Domain.Entities;
using SmartLanche.Infrastructure.Data;

namespace SmartLanche.Infrastructure.Repositories;

public class InventoryMovementRepository : IInventoryMovementRepository
{
    private readonly ApplicationDbContext _context;

    public InventoryMovementRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<InventoryMovement>> GetByItemAsync(int itemId, DateTime? fromDate, DateTime? toDate, CancellationToken cancellationToken = default)
    {
        var query = _context.InventoryMovements
            .AsNoTracking()
            .Where(m => m.InventoryItemId == itemId);

        if (fromDate.HasValue)
        {
            query = query.Where(m => m.DateTime >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            // Add 1 day to include the entire end day (up to 23:59:59)
            var endOfDay = toDate.Value.Date.AddDays(1);
            query = query.Where(m => m.DateTime < endOfDay);
        }

        return await query
            .OrderByDescending(m => m.DateTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<InventoryMovement>> GetByOrderAsync(int orderId, CancellationToken cancellationToken = default)
    {
        return await _context.InventoryMovements
            .AsNoTracking()
            .Where(m => m.OrderId == orderId)
            .OrderByDescending(m => m.DateTime)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(InventoryMovement movement, CancellationToken cancellationToken = default)
    {
        await _context.InventoryMovements.AddAsync(movement, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }
}