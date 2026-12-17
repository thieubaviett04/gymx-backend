using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class ElectronicContractRepository(ApplicationDbContext dbContext)
    : GenericRepository<ElectronicContract>(dbContext), IElectronicContractRepository
{
    private readonly ApplicationDbContext _dbContext = dbContext;

    public async Task<ElectronicContract?> GetBySigningTokenHashAsync(
        string signingTokenHash,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ElectronicContracts
            .FirstOrDefaultAsync(
                contract =>
                    contract.SigningTokenHash == signingTokenHash ||
                    contract.SecondarySigningTokenHash == signingTokenHash,
                cancellationToken);
    }

    public async Task<ElectronicContract?> GetByReferenceAsync(
        string documentType,
        Guid referenceId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ElectronicContracts
            .Where(contract => contract.DocumentType == documentType && contract.ReferenceId == referenceId)
            .OrderByDescending(contract => contract.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ElectronicContract?> GetByContractNumberAsync(
        string contractNumber,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = contractNumber.Trim();
        return await _dbContext.ElectronicContracts
            .Where(contract => EF.Functions.ILike(contract.ContractNumber, normalizedCode))
            .OrderByDescending(contract => contract.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ElectronicContract?> GetByDocumentHashAsync(
        string documentHashSha256,
        CancellationToken cancellationToken = default)
    {
        var normalizedHash = documentHashSha256.Trim().ToLowerInvariant();
        return await _dbContext.ElectronicContracts
            .Where(contract => contract.DocumentHashSha256 != null && contract.DocumentHashSha256.ToLower() == normalizedHash)
            .OrderByDescending(contract => contract.SignedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<bool> HasUnsignedRegistrationContractAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default) =>
        HasUnsignedContractAsync(ElectronicContractDocumentType.Registration, memberPackageId, cancellationToken);

    public Task<bool> HasSignedRegistrationContractAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default) =>
        HasSignedContractAsync(ElectronicContractDocumentType.Registration, memberPackageId, cancellationToken);

    public async Task<bool> HasUnsignedContractAsync(
        string documentType,
        Guid referenceId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ElectronicContracts
            .AsNoTracking()
            .AnyAsync(
                contract =>
                    contract.DocumentType == documentType &&
                    contract.ReferenceId == referenceId &&
                    contract.Status != ElectronicContractStatus.Signed &&
                    contract.Status != ElectronicContractStatus.Cancelled,
                cancellationToken);
    }

    public async Task<bool> HasSignedContractAsync(
        string documentType,
        Guid referenceId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ElectronicContracts
            .AsNoTracking()
            .AnyAsync(
                contract =>
                    contract.DocumentType == documentType &&
                    contract.ReferenceId == referenceId &&
                    contract.Status == ElectronicContractStatus.Signed,
                cancellationToken);
    }

    public async Task ReloadAsync(ElectronicContract contract, CancellationToken cancellationToken = default)
    {
        await _dbContext.Entry(contract).ReloadAsync(cancellationToken);
    }
}
