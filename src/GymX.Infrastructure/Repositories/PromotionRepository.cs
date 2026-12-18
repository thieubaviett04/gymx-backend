using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Entities.Packages;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class PromotionRepository(ApplicationDbContext context)
    : GenericRepository<Promotion>(context), IPromotionRepository
{
    public async Task<IReadOnlyList<Promotion>> GetActiveListAsync(CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsNoTracking()
            .Where(p => !p.IsDeleted && p.IsActive)
            .OrderByDescending(p => p.CreatedDate)
            .ToListAsync(cancellationToken);
    }

    public Task<Promotion?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return DbSet.FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, cancellationToken);
    }

    public Task<bool> ExistsNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default)
    {
        var normalized = name.Trim().ToLower();
        return DbSet.AnyAsync(
            p => p.Name.ToLower() == normalized && !p.IsDeleted && (!excludeId.HasValue || p.Id != excludeId.Value),
            cancellationToken);
    }
}
