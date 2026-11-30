using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class MemberPackageRepository(ApplicationDbContext context) : GenericRepository<MemberPackage>(context), IMemberPackageRepository
{
    public Task<MemberPackage?> GetActiveByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return DbSet
            .Where(mp => mp.MemberId == memberId && (mp.Status == MemberPackageStatus.Active || mp.Status == MemberPackageStatus.Suspended))
            .OrderByDescending(mp => mp.EndDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<MemberPackageDetailDto>> GetPackagesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return await (from mp in DbSet.AsNoTracking()
                      where mp.MemberId == memberId
                      join p in Context.Packages.AsNoTracking() on mp.PackageId equals p.Id
                      join targetMember in Context.Members.AsNoTracking() on mp.TransferredToMemberId equals targetMember.Id into targetMembers
                      from tm in targetMembers.DefaultIfEmpty()
                      join targetUser in Context.Users.AsNoTracking() on tm.UserId equals targetUser.Id into targetUsers
                      from tu in targetUsers.DefaultIfEmpty()
                      orderby mp.CreatedDate descending
                      select new MemberPackageDetailDto
                      {
                          Id = mp.Id,
                          PackageId = mp.PackageId,
                          PackageName = p.Name,
                          PackageCode = p.PackageCode,
                          Status = mp.Status,
                          StartDate = mp.StartDate.ToString("yyyy-MM-dd"),
                          EndDate = mp.EndDate.ToString("yyyy-MM-dd"),
                          TotalSessions = mp.TotalSessions,
                          UsedSessions = mp.UsedSessions,
                          RemainingSessions = mp.RemainingCheckins,
                          Price = mp.PriceAtPurchase,
                          FrozenUntil = mp.SuspendedUntil.HasValue ? ((DateOnly)mp.SuspendedUntil!).ToString("yyyy-MM-dd") : null,
                          FreezeReason = mp.SuspendedReason,
                          TransferredToMemberId = mp.TransferredToMemberId.HasValue ? mp.TransferredToMemberId!.Value.ToString() : null,
                          TransferredToMemberName = tu != null ? tu.FullName : null,
                          CreatedDate = mp.CreatedDate
                      }).ToListAsync(cancellationToken);
    }

    public Task<MemberPackage?> GetByIdAndMemberIdAsync(Guid id, Guid memberId, CancellationToken cancellationToken = default)
    {
        return DbSet.FirstOrDefaultAsync(mp => mp.Id == id && mp.MemberId == memberId, cancellationToken);
    }
}
