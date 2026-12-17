namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public interface IContractResendCooldownStore
{
    Task<bool> IsActiveAsync(
        string documentType,
        Guid referenceId,
        string signerRole,
        CancellationToken cancellationToken = default);

    Task SetAsync(
        string documentType,
        Guid referenceId,
        string signerRole,
        CancellationToken cancellationToken = default);
}
