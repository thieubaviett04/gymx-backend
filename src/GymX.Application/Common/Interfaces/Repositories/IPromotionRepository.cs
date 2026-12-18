using GymX.Domain.Entities.Packages;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IPromotionRepository : IGenericRepository<Promotion>
{
    Task<IReadOnlyList<Promotion>> GetActiveListAsync(CancellationToken cancellationToken = default);
    Task<Promotion?> GetActiveByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<bool> ExistsNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default);
}
