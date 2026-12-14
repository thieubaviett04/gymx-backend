using GymX.Domain.Common.Models;

namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public sealed record ContractOtpDispatchResult(
    string MaskedEmail,
    DateTime ExpiresAtUtc,
    int CooldownSeconds);

public interface IContractOtpService
{
    Task<Result<ContractOtpDispatchResult>> IssueOtpAsync(
        Guid contractId,
        string contractNumber,
        string memberFullName,
        string memberEmail,
        CancellationToken cancellationToken = default);

    Task<Result<DateTime>> VerifyOtpAsync(
        Guid contractId,
        string otpCode,
        CancellationToken cancellationToken = default);
}
