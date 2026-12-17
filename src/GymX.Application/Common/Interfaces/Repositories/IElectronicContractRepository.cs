using GymX.Domain.Entities.Contracts;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IElectronicContractRepository : IGenericRepository<ElectronicContract>
{
    Task<ElectronicContract?> GetBySigningTokenHashAsync(string signingTokenHash, CancellationToken cancellationToken = default);
    Task<ElectronicContract?> GetByReferenceAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default);
    Task<ElectronicContract?> GetByContractNumberAsync(string contractNumber, CancellationToken cancellationToken = default);
    Task<ElectronicContract?> GetByDocumentHashAsync(string documentHashSha256, CancellationToken cancellationToken = default);
    Task<bool> HasUnsignedRegistrationContractAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
    Task<bool> HasSignedRegistrationContractAsync(Guid memberPackageId, CancellationToken cancellationToken = default);
    Task<bool> HasUnsignedContractAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default);
    Task<bool> HasSignedContractAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default);
    Task ReloadAsync(ElectronicContract contract, CancellationToken cancellationToken = default);
}
