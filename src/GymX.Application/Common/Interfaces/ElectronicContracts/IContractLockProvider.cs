namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public interface IContractLockProvider
{
    SemaphoreSlim GetLock(Guid contractId);
}
