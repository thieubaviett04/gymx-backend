using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Tests.Modules.Members;

public class FakeRenewalHistoryRepo : IGenericRepository<MemberPackageRenewalHistory>
{
    public List<MemberPackageRenewalHistory> Items { get; } = [];
    public Task<MemberPackageRenewalHistory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(x => x.Id == id));
    public Task<IReadOnlyList<MemberPackageRenewalHistory>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MemberPackageRenewalHistory>>(Items);
    public Task AddAsync(MemberPackageRenewalHistory entity, CancellationToken cancellationToken = default) { Items.Add(entity); return Task.CompletedTask; }
    public Task AddRangeAsync(IEnumerable<MemberPackageRenewalHistory> entities, CancellationToken cancellationToken = default) { Items.AddRange(entities); return Task.CompletedTask; }
    public void Update(MemberPackageRenewalHistory entity) { }
    public void Delete(MemberPackageRenewalHistory entity) => Items.Remove(entity);
}
