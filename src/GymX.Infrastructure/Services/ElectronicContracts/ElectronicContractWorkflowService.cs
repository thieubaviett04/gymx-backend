using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Errors;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GymX.Infrastructure.Services.ElectronicContracts;

public sealed class ElectronicContractWorkflowService(
    IElectronicContractRepository electronicContractRepository,
    IMemberPackageRepository memberPackageRepository,
    IUnitOfWork unitOfWork,
    ElectronicContractSnapshotLoader snapshotLoader,
    ElectronicContractVerificationService verificationService,
    IElectronicContractTemplateBuilder templateBuilder,
    IElectronicContractTokenService tokenService,
    IElectronicContractPdfGenerator pdfGenerator,
    IPdfDigitalSigner digitalSigner,
    IPrivateContractStorage privateStorage,
    IContractOtpService otpService,
    IDistributedCache distributedCache,
    IServiceScopeFactory serviceScopeFactory,
    IElectronicContractEmailComposer emailComposer,
    IContractRealtimeNotifier realtimeNotifier,
    INotificationService notificationService,
    ILogger<ElectronicContractWorkflowService> logger) : IElectronicContractWorkflowService
{
    public async Task<Result<ElectronicContractSummaryDto>> CreateForRegistrationAsync(
        Guid memberPackageId,
        bool saveChangesAndNotify,
        CancellationToken cancellationToken = default)
    {
        var existingContract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Registration,
            memberPackageId,
            cancellationToken);

        if (existingContract is not null)
        {
            return await ResendSigningLinkAsync(memberPackageId, cancellationToken);
        }

        var loadedContextResult = await snapshotLoader.LoadForMemberPackageAsync(memberPackageId, cancellationToken);
        if (!loadedContextResult.IsSuccess)
        {
            return Result.Failure<ElectronicContractSummaryDto>(loadedContextResult.Error);
        }

        var context = loadedContextResult.Value;
        var nowUtc = DateTime.UtcNow;
        var generatedToken = tokenService.GenerateToken(nowUtc);
        var serializedSnapshot = templateBuilder.SerializeSnapshot(context.Snapshot);

        var contract = ElectronicContract.Create(
            documentType: ElectronicContractDocumentType.Registration,
            referenceId: context.MemberPackage.Id,
            memberId: context.MemberPackage.MemberId,
            contractNumber: context.Snapshot.ContractNumber,
            memberEmail: context.MemberEmail,
            templateVersion: context.Snapshot.TemplateVersion,
            contractSnapshotJson: serializedSnapshot,
            signingTokenHash: generatedToken.TokenHash,
            signingTokenExpiresAtUtc: generatedToken.ExpiresAtUtc);

        await electronicContractRepository.AddAsync(contract, cancellationToken);

        if (saveChangesAndNotify)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await SetResendCooldownAsync(memberPackageId, cancellationToken);
            await DispatchInvitationAndDisplayAsync(contract, context, generatedToken.SigningUrl, cancellationToken);
        }

        return Result.Success(MapSummary(contract, generatedToken.SigningUrl));
    }

    public async Task<Result<ElectronicContractSummaryDto>> ResendSigningLinkAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        return await IssueSigningLinkCoreAsync(memberPackageId, enforceCooldown: true, cancellationToken);
    }

    public async Task<Result<ElectronicContractSummaryDto>> RefreshPendingSnapshotAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        var existingContract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Registration,
            memberPackageId,
            cancellationToken);

        if (existingContract is null || existingContract.IsSigned() || existingContract.IsCancelled())
        {
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.NotFound);
        }

        return await IssueSigningLinkCoreAsync(memberPackageId, enforceCooldown: false, cancellationToken);
    }

    private async Task<Result<ElectronicContractSummaryDto>> IssueSigningLinkCoreAsync(
        Guid memberPackageId,
        bool enforceCooldown,
        CancellationToken cancellationToken)
    {
        var loadedContextResult = await snapshotLoader.LoadForMemberPackageAsync(memberPackageId, cancellationToken);
        if (!loadedContextResult.IsSuccess)
        {
            return Result.Failure<ElectronicContractSummaryDto>(loadedContextResult.Error);
        }

        var context = loadedContextResult.Value;
        var packageStatus = context.MemberPackage.Status;
        if (string.Equals(packageStatus, MemberPackageStatus.Cancelled, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(packageStatus, MemberPackageStatus.Expired, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.CannotResendForCancelledPackage);
        }

        var existingContract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Registration,
            memberPackageId,
            cancellationToken);

        if (existingContract is not null && existingContract.IsSigned())
        {
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.CannotResendForSignedContract);
        }

        if (enforceCooldown && await IsResendCooldownActiveAsync(memberPackageId, cancellationToken))
        {
            return Result.Failure<ElectronicContractSummaryDto>(ElectronicContractErrors.ResendSigningLinkCooldownActive);
        }

        var nowUtc = DateTime.UtcNow;
        var generatedToken = tokenService.GenerateToken(nowUtc);
        var serializedSnapshot = templateBuilder.SerializeSnapshot(context.Snapshot);

        ElectronicContract targetContract;
        if (existingContract is null)
        {
            targetContract = ElectronicContract.Create(
                documentType: ElectronicContractDocumentType.Registration,
                referenceId: context.MemberPackage.Id,
                memberId: context.MemberPackage.MemberId,
                contractNumber: context.Snapshot.ContractNumber,
                memberEmail: context.MemberEmail,
                templateVersion: context.Snapshot.TemplateVersion,
                contractSnapshotJson: serializedSnapshot,
                signingTokenHash: generatedToken.TokenHash,
                signingTokenExpiresAtUtc: generatedToken.ExpiresAtUtc);

            await electronicContractRepository.AddAsync(targetContract, cancellationToken);
        }
        else
        {
            existingContract.IssueNewSigningToken(
                generatedToken.TokenHash,
                generatedToken.ExpiresAtUtc,
                context.MemberEmail,
                serializedSnapshot);
            electronicContractRepository.Update(existingContract);
            targetContract = existingContract;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await SetResendCooldownAsync(memberPackageId, cancellationToken);
        await DispatchInvitationAndDisplayAsync(targetContract, context, generatedToken.SigningUrl, cancellationToken);

        return Result.Success(MapSummary(targetContract, generatedToken.SigningUrl));
    }

    public async Task<Result<ElectronicContractSummaryDto?>> GetByMemberPackageIdAsync(
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        var contract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Registration,
            memberPackageId,
            cancellationToken);

        if (contract is null)
        {
            return Result.Success<ElectronicContractSummaryDto?>(null);
        }

        if (!contract.IsSigned() && !contract.IsCancelled() && contract.IsTokenExpired(DateTime.UtcNow))
        {
            contract.MarkExpired();
            electronicContractRepository.Update(contract);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success<ElectronicContractSummaryDto?>(MapSummary(contract, signingUrl: null));
    }

    public async Task<Result<PublicContractSigningDto>> GetPublicSigningViewAsync(
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = tokenService.HashToken(rawToken);
        var contract = await electronicContractRepository.GetBySigningTokenHashAsync(tokenHash, cancellationToken);
        if (contract is null)
        {
            return Result.Failure<PublicContractSigningDto>(ElectronicContractErrors.InvalidSigningToken);
        }

        if (contract.IsCancelled())
        {
            return Result.Failure<PublicContractSigningDto>(ElectronicContractErrors.ContractCancelled);
        }

        var nowUtc = DateTime.UtcNow;
        var isExpired = !contract.IsSigned() && contract.IsTokenExpired(nowUtc);
        if (isExpired && contract.Status == ElectronicContractStatus.PendingSignature)
        {
            contract.MarkExpired();
            electronicContractRepository.Update(contract);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var snapshot = templateBuilder.DeserializeSnapshot(contract.ContractSnapshotJson);

        return Result.Success(new PublicContractSigningDto
        {
            ContractId = contract.Id,
            ContractNumber = contract.ContractNumber,
            DocumentType = contract.DocumentType,
            Status = contract.Status,
            MaskedMemberEmail = MaskEmail(contract.MemberEmail),
            SigningTokenExpiresAtUtc = contract.SigningTokenExpiresAtUtc,
            IsExpired = isExpired,
            IsSigned = contract.IsSigned(),
            SignedAtUtc = contract.SignedAtUtc,
            DocumentHashSha256 = contract.DocumentHashSha256,
            CertificateSubject = contract.CertificateSubject,
            CertificateSerialNumber = contract.CertificateSerialNumber,
            VerifyUrl = tokenService.BuildVerifyUrl(contract.ContractNumber),
            Snapshot = snapshot
        });
    }

    public async Task<Result<ContractOtpResponseDto>> RequestOtpAsync(
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = tokenService.HashToken(rawToken);
        var contract = await electronicContractRepository.GetBySigningTokenHashAsync(tokenHash, cancellationToken);
        if (contract is null)
        {
            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.InvalidSigningToken);
        }

        if (contract.IsCancelled())
        {
            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.ContractCancelled);
        }

        if (contract.IsSigned())
        {
            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.CannotResendForSignedContract);
        }

        if (contract.IsTokenExpired(DateTime.UtcNow))
        {
            contract.MarkExpired();
            electronicContractRepository.Update(contract);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<ContractOtpResponseDto>(ElectronicContractErrors.SigningTokenExpired);
        }

        var snapshot = templateBuilder.DeserializeSnapshot(contract.ContractSnapshotJson);
        var memberFullName = snapshot?.MemberFullName ?? "Hội viên GymX";

        var otpResult = await otpService.IssueOtpAsync(
            contract.Id,
            contract.ContractNumber,
            memberFullName,
            contract.MemberEmail,
            cancellationToken);

        if (!otpResult.IsSuccess)
        {
            return Result.Failure<ContractOtpResponseDto>(otpResult.Error);
        }

        return Result.Success(new ContractOtpResponseDto
        {
            MaskedEmail = otpResult.Value.MaskedEmail,
            ExpiresAtUtc = otpResult.Value.ExpiresAtUtc,
            CooldownSeconds = otpResult.Value.CooldownSeconds
        });
    }

    public async Task<Result<SignElectronicContractResultDto>> SignContractAsync(
        string rawToken,
        string otpCode,
        string signatureImageBase64,
        bool acceptedTerms,
        string? signerIpAddress,
        string? signerUserAgent,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = tokenService.HashToken(rawToken);
        var contract = await electronicContractRepository.GetBySigningTokenHashAsync(tokenHash, cancellationToken);
        if (contract is null)
        {
            return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.InvalidSigningToken);
        }

        if (contract.IsSigned())
        {
            return Result.Success(BuildSignedResultDto(contract, emailDelivered: true));
        }

        if (contract.IsCancelled())
        {
            return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.ContractCancelled);
        }

        var nowUtc = DateTime.UtcNow;
        if (contract.IsTokenExpired(nowUtc))
        {
            contract.MarkExpired();
            electronicContractRepository.Update(contract);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.SigningTokenExpired);
        }

        if (!acceptedTerms)
        {
            return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.TermsAgreementRequired);
        }

        var decodedSignatureBytes = DecodeSignaturePng(signatureImageBase64);
        if (decodedSignatureBytes is null)
        {
            return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.InvalidSignatureImage);
        }

        var otpVerificationResult = await otpService.VerifyOtpAsync(contract.Id, otpCode, cancellationToken);
        if (!otpVerificationResult.IsSuccess)
        {
            return Result.Failure<SignElectronicContractResultDto>(otpVerificationResult.Error);
        }

        var snapshot = templateBuilder.DeserializeSnapshot(contract.ContractSnapshotJson);
        if (snapshot is null)
        {
            return Result.Failure<SignElectronicContractResultDto>(ElectronicContractErrors.NotFound);
        }

        var signedAtUtc = DateTime.UtcNow;
        var otpVerifiedAtUtc = otpVerificationResult.Value;
        var verifyUrl = tokenService.BuildVerifyUrl(contract.ContractNumber);
        var activeCertMeta = digitalSigner.GetActiveCertificateMetadata();
        var normalizedIp = string.IsNullOrWhiteSpace(signerIpAddress) ? "unknown" : signerIpAddress.Trim();

        var unsignedPdfBytes = pdfGenerator.GenerateContractPdf(new ElectronicContractPdfRenderRequest(
            Snapshot: snapshot,
            CustomerSignaturePngBytes: decodedSignatureBytes,
            SignedAtVn: signedAtUtc.AddHours(7),
            OtpVerifiedAtVn: otpVerifiedAtUtc.AddHours(7),
            SignerIpAddress: normalizedIp,
            VerifyUrl: verifyUrl,
            CertificateSubject: activeCertMeta.CertificateSubject,
            CertificateSerialNumber: activeCertMeta.CertificateSerialNumber));

        var signedPdfResult = digitalSigner.SignPdf(
            unsignedPdfBytes,
            contract.ContractNumber,
            $"Ký số xác thực hợp đồng điện tử {contract.ContractNumber}",
            snapshot.OrganizationAddress);

        var signatureStoragePath = await privateStorage.SaveSignatureImageAsync(
            contract.ContractNumber,
            contract.Id,
            decodedSignatureBytes,
            cancellationToken);

        var pdfStoragePath = await privateStorage.SaveContractPdfAsync(
            contract.ContractNumber,
            contract.Id,
            signedPdfResult.SignedPdfBytes,
            cancellationToken);

        contract.MarkSigned(
            signedAtUtc: signedAtUtc,
            otpVerifiedAtUtc: otpVerifiedAtUtc,
            customerSignatureStoragePath: signatureStoragePath,
            signedPdfStoragePath: pdfStoragePath,
            documentHashSha256: signedPdfResult.DocumentHashSha256,
            certificateSubject: signedPdfResult.Metadata.CertificateSubject,
            certificateIssuer: signedPdfResult.Metadata.CertificateIssuer,
            certificateThumbprint: signedPdfResult.Metadata.CertificateThumbprint,
            certificateSerialNumber: signedPdfResult.Metadata.CertificateSerialNumber,
            signatureAlgorithm: signedPdfResult.Metadata.SignatureAlgorithm,
            signerIpAddress: normalizedIp,
            signerUserAgent: TruncateUserAgent(signerUserAgent));

        electronicContractRepository.Update(contract);

        var memberPackage = await memberPackageRepository.GetByIdAsync(contract.ReferenceId, cancellationToken);
        if (memberPackage is not null)
        {
            var signedDateVn = DateOnly.FromDateTime(signedAtUtc.AddHours(7));
            memberPackage.MarkSignedAwaitingPayment(signedDateVn);
            memberPackageRepository.Update(memberPackage);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        try
        {
            await realtimeNotifier.NotifyContractSignedAsync(new ContractSignedRealtimePayload(
                MemberPackageId: contract.ReferenceId,
                ElectronicContractId: contract.Id,
                ContractNumber: contract.ContractNumber,
                MemberFullName: snapshot.MemberFullName,
                SignedAtUtc: signedAtUtc,
                DocumentHashSha256: signedPdfResult.DocumentHashSha256),
                cancellationToken);
        }
        catch (Exception realtimeException)
        {
            logger.LogError(realtimeException, "Không thể phát sự kiện SignalR sau khi ký hợp đồng {ContractNumber}", contract.ContractNumber);
        }

        try
        {
            await notificationService.NotifyActivityAsync(
                "Hội viên đã ký hợp đồng điện tử",
                $"hội viên {snapshot.MemberFullName} đã ký số thành công hợp đồng {contract.ContractNumber} ({snapshot.PackageName}).",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }
        catch (Exception notifyException)
        {
            logger.LogError(notifyException, "Không thể ghi nhận thông báo nội bộ cho hợp đồng {ContractNumber}", contract.ContractNumber);
        }

        var emailDelivered = false;
        try
        {
            emailDelivered = await emailComposer.SendSignedContractPdfAsync(
                memberEmail: contract.MemberEmail,
                memberFullName: snapshot.MemberFullName,
                contractNumber: contract.ContractNumber,
                packageName: snapshot.PackageName,
                signedAtUtc: signedAtUtc,
                documentHashSha256: signedPdfResult.DocumentHashSha256,
                verifyUrl: verifyUrl,
                signedPdfBytes: signedPdfResult.SignedPdfBytes,
                cancellationToken: cancellationToken);
        }
        catch (Exception emailException)
        {
            logger.LogError(emailException, "Gửi Email đính kèm PDF đã ký số thất bại cho hợp đồng {ContractNumber}", contract.ContractNumber);
        }

        return Result.Success(BuildSignedResultDto(contract, emailDelivered));
    }

    public async Task<Result<ContractPdfFileDto>> DownloadSignedPdfByIdAsync(
        Guid contractId,
        CancellationToken cancellationToken = default)
    {
        var contract = await electronicContractRepository.GetByIdAsync(contractId, cancellationToken);
        return await ReadSignedPdfResultAsync(contract, cancellationToken);
    }

    public async Task<Result<ContractPdfFileDto>> DownloadSignedPdfByTokenAsync(
        string rawToken,
        CancellationToken cancellationToken = default)
    {
        var tokenHash = tokenService.HashToken(rawToken);
        var contract = await electronicContractRepository.GetBySigningTokenHashAsync(tokenHash, cancellationToken);
        return await ReadSignedPdfResultAsync(contract, cancellationToken);
    }

    public Task<Result<ContractVerificationResultDto>> VerifyByContractNumberAsync(
        string contractNumber,
        CancellationToken cancellationToken = default) =>
        verificationService.VerifyByContractNumberAsync(contractNumber, cancellationToken);

    public Task<Result<ContractVerificationResultDto>> VerifyUploadedPdfAsync(
        byte[] pdfBytes,
        CancellationToken cancellationToken = default) =>
        verificationService.VerifyUploadedPdfAsync(pdfBytes, cancellationToken);

    private async Task<Result<ContractPdfFileDto>> ReadSignedPdfResultAsync(
        ElectronicContract? contract,
        CancellationToken cancellationToken)
    {
        if (contract is null)
        {
            return Result.Failure<ContractPdfFileDto>(ElectronicContractErrors.NotFound);
        }

        if (!contract.IsSigned() || string.IsNullOrWhiteSpace(contract.SignedPdfStoragePath))
        {
            return Result.Failure<ContractPdfFileDto>(ElectronicContractErrors.SignedPdfNotAvailable);
        }

        var pdfBytes = await privateStorage.ReadFileAsync(contract.SignedPdfStoragePath, cancellationToken);
        if (pdfBytes is null || pdfBytes.Length == 0)
        {
            return Result.Failure<ContractPdfFileDto>(ElectronicContractErrors.SignedPdfNotAvailable);
        }

        return Result.Success(new ContractPdfFileDto
        {
            FileBytes = pdfBytes,
            FileName = $"HopDong_{contract.ContractNumber}.pdf",
            ContentType = "application/pdf"
        });
    }

    private async Task<bool> IsResendCooldownActiveAsync(Guid memberPackageId, CancellationToken cancellationToken)
    {
        var value = await distributedCache.GetStringAsync($"ec:resend:{memberPackageId:N}", cancellationToken);
        return !string.IsNullOrEmpty(value);
    }

    private Task SetResendCooldownAsync(Guid memberPackageId, CancellationToken cancellationToken)
    {
        return distributedCache.SetStringAsync(
            $"ec:resend:{memberPackageId:N}",
            "1",
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60)
            },
            cancellationToken);
    }

    private async Task DispatchInvitationAndDisplayAsync(
        ElectronicContract contract,
        LoadedContractRegistrationContext context,
        string signingUrl,
        CancellationToken cancellationToken)
    {
        var memberEmail = context.MemberEmail;
        var memberFullName = context.MemberFullName;
        var contractNumber = contract.ContractNumber;
        var packageName = context.PackageName;
        var finalTotalAmount = context.Snapshot.FinalTotalAmount;
        var expiresAtUtc = contract.SigningTokenExpiresAtUtc;

        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = serviceScopeFactory.CreateScope();
                var scopedEmailComposer = scope.ServiceProvider.GetRequiredService<IElectronicContractEmailComposer>();
                await scopedEmailComposer.SendSigningInvitationAsync(
                    memberEmail: memberEmail,
                    memberFullName: memberFullName,
                    contractNumber: contractNumber,
                    packageName: packageName,
                    finalTotalAmount: finalTotalAmount,
                    signingUrl: signingUrl,
                    expiresAtUtc: expiresAtUtc,
                    cancellationToken: CancellationToken.None);
            }
            catch (Exception emailException)
            {
                logger.LogError(emailException, "Không thể gửi Email mời ký hợp đồng {ContractNumber}", contractNumber);
            }
        }, CancellationToken.None);

        try
        {
            await realtimeNotifier.NotifyContractSigningRequestedAsync(new ContractSigningDisplayPayload(
                MemberPackageId: contract.ReferenceId,
                ElectronicContractId: contract.Id,
                ContractNumber: contract.ContractNumber,
                MemberFullName: context.MemberFullName,
                MemberCode: context.MemberCode,
                PackageName: context.PackageName,
                FinalTotalAmount: context.Snapshot.FinalTotalAmount,
                SigningUrl: signingUrl,
                ExpiresAtUtc: contract.SigningTokenExpiresAtUtc),
                cancellationToken);
        }
        catch (Exception realtimeException)
        {
            logger.LogError(realtimeException, "Không thể đẩy trạng thái chờ ký lên màn hình phụ cho hợp đồng {ContractNumber}", contract.ContractNumber);
        }
    }

    private ElectronicContractSummaryDto MapSummary(ElectronicContract contract, string? signingUrl)
    {
        return new ElectronicContractSummaryDto
        {
            Id = contract.Id,
            DocumentType = contract.DocumentType,
            ReferenceId = contract.ReferenceId,
            MemberId = contract.MemberId,
            ContractNumber = contract.ContractNumber,
            TemplateVersion = contract.TemplateVersion,
            Status = contract.Status,
            MemberEmail = contract.MemberEmail,
            SigningTokenExpiresAtUtc = contract.SigningTokenExpiresAtUtc,
            SigningUrl = signingUrl,
            OtpVerifiedAtUtc = contract.OtpVerifiedAtUtc,
            SignedAtUtc = contract.SignedAtUtc,
            SignerIpAddress = contract.SignerIpAddress,
            SignerUserAgent = contract.SignerUserAgent,
            HasSignedPdf = contract.IsSigned() && !string.IsNullOrWhiteSpace(contract.SignedPdfStoragePath),
            DocumentHashSha256 = contract.DocumentHashSha256,
            CertificateSubject = contract.CertificateSubject,
            CertificateIssuer = contract.CertificateIssuer,
            CertificateThumbprint = contract.CertificateThumbprint,
            CertificateSerialNumber = contract.CertificateSerialNumber,
            SignatureAlgorithm = contract.SignatureAlgorithm,
            VerifyUrl = tokenService.BuildVerifyUrl(contract.ContractNumber)
        };
    }

    private SignElectronicContractResultDto BuildSignedResultDto(ElectronicContract contract, bool emailDelivered)
    {
        return new SignElectronicContractResultDto
        {
            ContractId = contract.Id,
            ContractNumber = contract.ContractNumber,
            Status = contract.Status,
            SignedAtUtc = contract.SignedAtUtc ?? DateTime.UtcNow,
            DocumentHashSha256 = contract.DocumentHashSha256 ?? string.Empty,
            CertificateSubject = contract.CertificateSubject ?? string.Empty,
            CertificateIssuer = contract.CertificateIssuer ?? string.Empty,
            CertificateThumbprint = contract.CertificateThumbprint ?? string.Empty,
            CertificateSerialNumber = contract.CertificateSerialNumber ?? string.Empty,
            SignatureAlgorithm = contract.SignatureAlgorithm ?? ElectronicContractDefaults.SignatureAlgorithm,
            VerifyUrl = tokenService.BuildVerifyUrl(contract.ContractNumber),
            EmailDelivered = emailDelivered
        };
    }

    private static byte[]? DecodeSignaturePng(string rawBase64)
    {
        if (string.IsNullOrWhiteSpace(rawBase64))
        {
            return null;
        }

        var trimmed = rawBase64.Trim();
        var commaIndex = trimmed.IndexOf(',');
        if (commaIndex >= 0)
        {
            trimmed = trimmed[(commaIndex + 1)..];
        }

        try
        {
            var decodedBytes = Convert.FromBase64String(trimmed);
            if (decodedBytes.Length < 16 || decodedBytes.Length > ElectronicContractDefaults.MaxSignatureImageBytes)
            {
                return null;
            }

            var isPngSignature = decodedBytes[0] == 0x89 && decodedBytes[1] == 0x50 && decodedBytes[2] == 0x4E && decodedBytes[3] == 0x47;
            return isPngSignature ? decodedBytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private static string MaskEmail(string email)
    {
        var parts = email.Trim().Split('@');
        if (parts.Length != 2)
        {
            return "***";
        }

        var localPart = parts[0];
        var visiblePrefix = localPart.Length <= 2 ? localPart[..1] : localPart[..2];
        return $"{visiblePrefix}***@{parts[1]}";
    }

    private static string? TruncateUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return null;
        }

        var trimmed = userAgent.Trim();
        return trimmed.Length <= 512 ? trimmed : trimmed[..512];
    }
}
