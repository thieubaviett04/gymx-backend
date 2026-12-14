using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;

namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public interface IElectronicContractWorkflowService
{
    Task<Result<ElectronicContractSummaryDto>> CreateForRegistrationAsync(
        Guid memberPackageId,
        bool saveChangesAndNotify,
        CancellationToken cancellationToken = default);

    Task<Result<ElectronicContractSummaryDto>> ResendSigningLinkAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default);

    Task<Result<ElectronicContractSummaryDto>> RefreshPendingSnapshotAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default);

    Task<Result<ElectronicContractSummaryDto?>> GetByMemberPackageIdAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default);

    Task<Result<PublicContractSigningDto>> GetPublicSigningViewAsync(
        string rawToken,
        CancellationToken cancellationToken = default);

    Task<Result<ContractOtpResponseDto>> RequestOtpAsync(
        string rawToken,
        CancellationToken cancellationToken = default);

    Task<Result<SignElectronicContractResultDto>> SignContractAsync(
        string rawToken,
        string otpCode,
        string signatureImageBase64,
        bool acceptedTerms,
        string? signerIpAddress,
        string? signerUserAgent,
        CancellationToken cancellationToken = default);

    Task<Result<ContractPdfFileDto>> DownloadSignedPdfByIdAsync(
        Guid contractId,
        CancellationToken cancellationToken = default);

    Task<Result<ContractPdfFileDto>> DownloadSignedPdfByTokenAsync(
        string rawToken,
        CancellationToken cancellationToken = default);

    Task<Result<ContractVerificationResultDto>> VerifyByContractNumberAsync(
        string contractNumber,
        CancellationToken cancellationToken = default);

    Task<Result<ContractVerificationResultDto>> VerifyUploadedPdfAsync(
        byte[] pdfBytes,
        CancellationToken cancellationToken = default);
}
