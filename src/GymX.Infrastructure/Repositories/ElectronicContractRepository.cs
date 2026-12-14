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
                contract => contract.SigningTokenHash == signingTokenHash,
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

    public async Task<bool> HasUnsignedRegistrationContractAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ElectronicContracts
            .AsNoTracking()
            .AnyAsync(
                contract =>
                    contract.DocumentType == ElectronicContractDocumentType.Registration &&
                    contract.ReferenceId == memberPackageId &&
                    contract.Status != ElectronicContractStatus.Signed &&
                    contract.Status != ElectronicContractStatus.Cancelled,
                cancellationToken);
    }

    public async Task<bool> HasSignedRegistrationContractAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ElectronicContracts
            .AsNoTracking()
            .AnyAsync(
                contract =>
                    contract.DocumentType == ElectronicContractDocumentType.Registration &&
                    contract.ReferenceId == memberPackageId &&
                    contract.Status == ElectronicContractStatus.Signed,
                cancellationToken);
    }
}
