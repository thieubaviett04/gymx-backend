using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Domain.Constants.Contracts;
using Microsoft.Extensions.Caching.Distributed;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ElectronicContractResendCooldown(IDistributedCache distributedCache)
    : IContractResendCooldownStore
{
    public async Task<bool> IsActiveAsync(
        string documentType,
        Guid referenceId,
        string signerRole,
        CancellationToken cancellationToken = default)
    {
        var value = await distributedCache.GetStringAsync(
            BuildKey(documentType, referenceId, signerRole),
            cancellationToken);
        return !string.IsNullOrEmpty(value);
    }

    public Task SetAsync(
        string documentType,
        Guid referenceId,
        string signerRole,
        CancellationToken cancellationToken = default)
    {
        return distributedCache.SetStringAsync(
            BuildKey(documentType, referenceId, signerRole),
            "1",
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(ElectronicContractDefaults.ResendLinkCooldownSeconds)
            },
            cancellationToken);
    }

    private static string BuildKey(string documentType, Guid referenceId, string signerRole)
    {
        if (string.Equals(documentType, ElectronicContractDocumentType.Registration, StringComparison.OrdinalIgnoreCase))
            return $"ec:resend:{referenceId:N}";

        return $"ec:resend:{documentType.ToLowerInvariant()}:{referenceId:N}:{signerRole.ToLowerInvariant()}";
    }
}
