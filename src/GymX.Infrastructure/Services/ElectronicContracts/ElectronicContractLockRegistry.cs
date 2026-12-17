using System.Collections.Concurrent;
using GymX.Application.Common.Interfaces.ElectronicContracts;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ElectronicContractLockRegistry : IContractLockProvider
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> contractLocks = new();

    public SemaphoreSlim GetLock(Guid contractId) =>
        contractLocks.GetOrAdd(contractId, _ => new SemaphoreSlim(1, 1));
}
