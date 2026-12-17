using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Entities.Identity;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class FaceDataRepository(ApplicationDbContext context) : GenericRepository<FaceData>(context), IFaceDataRepository
{
    public Task<FaceData?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        DbSet.FirstOrDefaultAsync(f => f.UserId == userId, cancellationToken);

    public Task<FaceData?> GetByExternalFaceIdAsync(string externalFaceId, CancellationToken cancellationToken = default) =>
        DbSet.FirstOrDefaultAsync(f => f.ExternalFaceId == externalFaceId, cancellationToken);

    public async Task<IReadOnlyList<FaceData>> GetActiveExcludingUserAsync(Guid excludedUserId, CancellationToken cancellationToken = default) =>
        await DbSet.Where(f => f.Status == FaceDataStatus.Active && f.UserId != excludedUserId).ToListAsync(cancellationToken);
}
