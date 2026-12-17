using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using GymX.Domain.Events.Contracts;

namespace GymX.Domain.Entities.Contracts;

public class ElectronicContract : AggregateRoot
{
    public string DocumentType { get; private set; } = ElectronicContractDocumentType.Registration;
    public Guid ReferenceId { get; private set; }
    public Guid MemberId { get; private set; }
    public string ContractNumber { get; private set; } = string.Empty;
    public string TemplateVersion { get; private set; } = ElectronicContractDefaults.CurrentTemplateVersion;
    public string ContractSnapshotJson { get; private set; } = string.Empty;
    public string Status { get; private set; } = ElectronicContractStatus.PendingSignature;

    public string SigningTokenHash { get; private set; } = string.Empty;
    public DateTime SigningTokenExpiresAtUtc { get; private set; }

    public string MemberEmail { get; private set; } = string.Empty;
    public DateTime? OtpVerifiedAtUtc { get; private set; }
    public string? CustomerSignatureStoragePath { get; private set; }
    public string? SignerIpAddress { get; private set; }
    public string? SignerUserAgent { get; private set; }
    public DateTime? PrimarySignedAtUtc { get; private set; }
    public DateTime? SignedAtUtc { get; private set; }

    public Guid? SecondaryMemberId { get; private set; }
    public string? SecondaryMemberEmail { get; private set; }
    public string? SecondarySigningTokenHash { get; private set; }
    public DateTime? SecondarySigningTokenExpiresAtUtc { get; private set; }
    public DateTime? SecondaryOtpVerifiedAtUtc { get; private set; }
    public string? SecondarySignatureStoragePath { get; private set; }
    public string? SecondarySignerIpAddress { get; private set; }
    public string? SecondarySignerUserAgent { get; private set; }
    public DateTime? SecondarySignedAtUtc { get; private set; }

    public string? SignedPdfStoragePath { get; private set; }
    public string? DocumentHashSha256 { get; private set; }
    public string? CertificateSubject { get; private set; }
    public string? CertificateIssuer { get; private set; }
    public string? CertificateThumbprint { get; private set; }
    public string? CertificateSerialNumber { get; private set; }
    public string? SignatureAlgorithm { get; private set; }

    protected ElectronicContract() { }

    public static ElectronicContract Create(
        string documentType,
        Guid referenceId,
        Guid memberId,
        string contractNumber,
        string memberEmail,
        string templateVersion,
        string contractSnapshotJson,
        string signingTokenHash,
        DateTime signingTokenExpiresAtUtc,
        Guid? secondaryMemberId = null,
        string? secondaryMemberEmail = null,
        string? secondarySigningTokenHash = null,
        DateTime? secondarySigningTokenExpiresAtUtc = null)
    {
        return new ElectronicContract
        {
            DocumentType = documentType,
            ReferenceId = referenceId,
            MemberId = memberId,
            ContractNumber = contractNumber.Trim(),
            MemberEmail = memberEmail.Trim(),
            TemplateVersion = templateVersion.Trim(),
            ContractSnapshotJson = contractSnapshotJson,
            Status = ElectronicContractStatus.PendingSignature,
            SigningTokenHash = signingTokenHash,
            SigningTokenExpiresAtUtc = signingTokenExpiresAtUtc,
            SecondaryMemberId = secondaryMemberId,
            SecondaryMemberEmail = string.IsNullOrWhiteSpace(secondaryMemberEmail) ? null : secondaryMemberEmail.Trim(),
            SecondarySigningTokenHash = secondarySigningTokenHash,
            SecondarySigningTokenExpiresAtUtc = secondarySigningTokenExpiresAtUtc
        };
    }

    public bool RequiresDualSignature() => SecondaryMemberId.HasValue;

    public bool IsSigned() => string.Equals(Status, ElectronicContractStatus.Signed, StringComparison.OrdinalIgnoreCase);

    public bool IsPartiallySigned() => string.Equals(Status, ElectronicContractStatus.PartiallySigned, StringComparison.OrdinalIgnoreCase);

    public bool IsCancelled() => string.Equals(Status, ElectronicContractStatus.Cancelled, StringComparison.OrdinalIgnoreCase);

    public bool HasPrimarySigned() => PrimarySignedAtUtc.HasValue || (!RequiresDualSignature() && IsSigned());

    public bool HasSecondarySigned() => SecondarySignedAtUtc.HasValue;

    public bool HasAnyPartySigned() => HasPrimarySigned() || HasSecondarySigned() || IsSigned();

    public bool IsAllPartiesSigned() => RequiresDualSignature()
        ? HasPrimarySigned() && HasSecondarySigned()
        : HasPrimarySigned();

    public bool IsAwaitingSecondPartySignature() => RequiresDualSignature() && !IsAllPartiesSigned();

    public bool CanUpdateSnapshot() => !HasAnyPartySigned();

    public string GetDigitalSignatureReason() => DocumentType.ToUpperInvariant() switch
    {
        ElectronicContractDocumentType.Renewal => $"Ký số xác thực phụ lục gia hạn hợp đồng {ContractNumber}",
        ElectronicContractDocumentType.Transfer => $"Ký số xác thực biên bản chuyển nhượng hợp đồng 3 bên {ContractNumber}",
        _ => $"Ký số xác thực hợp đồng điện tử {ContractNumber}"
    };

    public DateTime GetEffectiveSignedAtUtc(string signerRole, DateTime fallbackUtc) =>
        SignedAtUtc
        ?? (string.Equals(signerRole, ElectronicContractSignerRole.Secondary, StringComparison.OrdinalIgnoreCase)
            ? SecondarySignedAtUtc
            : PrimarySignedAtUtc)
        ?? fallbackUtc;

    public static bool TryDecodeSignaturePng(string rawBase64, out byte[] decodedBytes)
    {
        decodedBytes = [];
        if (string.IsNullOrWhiteSpace(rawBase64))
            return false;

        var trimmed = rawBase64.Trim();
        var commaIndex = trimmed.IndexOf(',');
        if (commaIndex >= 0)
            trimmed = trimmed[(commaIndex + 1)..];

        try
        {
            var bytes = Convert.FromBase64String(trimmed);
            if (bytes.Length < 16 || bytes.Length > ElectronicContractDefaults.MaxSignatureImageBytes)
                return false;

            if (bytes[0] != 0x89 || bytes[1] != 0x50 || bytes[2] != 0x4E || bytes[3] != 0x47)
                return false;

            decodedBytes = bytes;
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool IsValidPdfPayload(byte[]? pdfBytes) =>
        pdfBytes is not null &&
        pdfBytes.Length >= 5 &&
        pdfBytes.Length <= ElectronicContractDefaults.MaxVerifyPdfBytes &&
        pdfBytes[0] == '%' &&
        pdfBytes[1] == 'P' &&
        pdfBytes[2] == 'D' &&
        pdfBytes[3] == 'F';

    public Result<(bool IssuePrimary, bool IssueSecondary, bool CanUpdateSnapshot)> ResolveTransferResendPlan(string? requestedSignerRole)
    {
        if (IsSigned())
            return Result.Failure<(bool, bool, bool)>(ElectronicContractErrors.CannotResendForSignedContract);

        var requestedRole = ElectronicContractSignerRole.NormalizeOptional(requestedSignerRole);
        var primarySigned = HasPrimarySigned();
        var secondarySigned = HasSecondarySigned();

        if ((requestedRole == ElectronicContractSignerRole.Primary && primarySigned) ||
            (requestedRole == ElectronicContractSignerRole.Secondary && secondarySigned))
            return Result.Failure<(bool, bool, bool)>(ElectronicContractErrors.SignerAlreadySigned);

        var issuePrimary = !primarySigned && (requestedRole is null or ElectronicContractSignerRole.Primary);
        var issueSecondary = !secondarySigned && (requestedRole is null or ElectronicContractSignerRole.Secondary);
        return !issuePrimary && !issueSecondary
            ? Result.Failure<(bool, bool, bool)>(ElectronicContractErrors.CannotResendForSignedContract)
            : Result.Success((issuePrimary, issueSecondary, CanUpdateSnapshot()));
    }

    public void RotateDualSigningTokens(
        string? primaryTokenHash,
        DateTime? primaryExpiresAtUtc,
        string? primaryEmail,
        string? secondaryTokenHash,
        DateTime? secondaryExpiresAtUtc,
        string? secondaryEmail,
        string? snapshotJson)
    {
        var allowSnapshotUpdate = CanUpdateSnapshot();
        if (!string.IsNullOrWhiteSpace(primaryTokenHash) && primaryExpiresAtUtc.HasValue)
        {
            IssueNewSigningToken(
                primaryTokenHash,
                primaryExpiresAtUtc.Value,
                allowSnapshotUpdate ? primaryEmail : null,
                allowSnapshotUpdate ? snapshotJson : null);
        }

        if (!string.IsNullOrWhiteSpace(secondaryTokenHash) && secondaryExpiresAtUtc.HasValue)
        {
            IssueNewSecondarySigningToken(
                secondaryTokenHash,
                secondaryExpiresAtUtc.Value,
                allowSnapshotUpdate ? secondaryEmail : null,
                allowSnapshotUpdate ? snapshotJson : null);
        }
    }

    public void RecordSignatureForRole(
        string signerRole,
        DateTime signedAtUtc,
        DateTime otpVerifiedAtUtc,
        string signatureStoragePath,
        string? signerIpAddress,
        string? signerUserAgent)
    {
        var normalizedIp = NormalizeIpAddress(signerIpAddress);
        var normalizedAgent = TruncateUserAgent(signerUserAgent);

        if (string.Equals(signerRole, ElectronicContractSignerRole.Secondary, StringComparison.OrdinalIgnoreCase))
        {
            RecordSecondarySignature(signedAtUtc, otpVerifiedAtUtc, signatureStoragePath, normalizedIp, normalizedAgent);
            return;
        }

        RecordPrimarySignature(signedAtUtc, otpVerifiedAtUtc, signatureStoragePath, normalizedIp, normalizedAgent);
    }

    public void SealCompletedSignature(
        DateTime signedAtUtc,
        DateOnly signedDateVietnam,
        DateTime otpVerifiedAtUtc,
        string signatureStoragePath,
        string signedPdfStoragePath,
        string documentHashSha256,
        string certificateSubject,
        string certificateIssuer,
        string certificateThumbprint,
        string certificateSerialNumber,
        string signatureAlgorithm,
        string? signerIpAddress,
        string? signerUserAgent)
    {
        if (RequiresDualSignature())
        {
            MarkSealedDualSigned(
                signedAtUtc,
                signedPdfStoragePath,
                documentHashSha256,
                certificateSubject,
                certificateIssuer,
                certificateThumbprint,
                certificateSerialNumber,
                signatureAlgorithm);
        }
        else
        {
            MarkSigned(
                signedAtUtc,
                otpVerifiedAtUtc,
                signatureStoragePath,
                signedPdfStoragePath,
                documentHashSha256,
                certificateSubject,
                certificateIssuer,
                certificateThumbprint,
                certificateSerialNumber,
                signatureAlgorithm,
                NormalizeIpAddress(signerIpAddress),
                TruncateUserAgent(signerUserAgent));
        }

        AddDomainEvent(new ElectronicContractSignedDomainEvent(
            DocumentType,
            ReferenceId,
            signedDateVietnam,
            signedAtUtc));
    }

    private static string NormalizeIpAddress(string? ipAddress) =>
        string.IsNullOrWhiteSpace(ipAddress) ? "unknown" : ipAddress.Trim();

    private static string? TruncateUserAgent(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return null;

        var trimmed = userAgent.Trim();
        return trimmed.Length <= 512 ? trimmed : trimmed[..512];
    }

    public string? ResolveSignerRoleByTokenHash(string tokenHash)
    {
        if (string.Equals(SigningTokenHash, tokenHash, StringComparison.Ordinal))
        {
            return ElectronicContractSignerRole.Primary;
        }

        if (!string.IsNullOrWhiteSpace(SecondarySigningTokenHash) &&
            string.Equals(SecondarySigningTokenHash, tokenHash, StringComparison.Ordinal))
        {
            return ElectronicContractSignerRole.Secondary;
        }

        return null;
    }

    public string GetSignerEmail(string signerRole)
    {
        return string.Equals(signerRole, ElectronicContractSignerRole.Secondary, StringComparison.OrdinalIgnoreCase)
            ? (SecondaryMemberEmail ?? string.Empty)
            : MemberEmail;
    }

    public string GetMaskedSignerEmail(string signerRole)
    {
        var email = GetSignerEmail(signerRole);
        var parts = email.Trim().Split('@');
        if (parts.Length != 2)
            return "***";

        var visiblePrefix = parts[0].Length <= 2 ? parts[0][..1] : parts[0][..2];
        return $"{visiblePrefix}***@{parts[1]}";
    }

    public DateTime GetSigningTokenExpiresAtUtc(string signerRole)
    {
        return string.Equals(signerRole, ElectronicContractSignerRole.Secondary, StringComparison.OrdinalIgnoreCase)
            ? (SecondarySigningTokenExpiresAtUtc ?? SigningTokenExpiresAtUtc)
            : SigningTokenExpiresAtUtc;
    }

    public bool IsSignerAlreadySigned(string signerRole)
    {
        return string.Equals(signerRole, ElectronicContractSignerRole.Secondary, StringComparison.OrdinalIgnoreCase)
            ? HasSecondarySigned()
            : HasPrimarySigned();
    }

    public bool IsTokenExpired(DateTime currentUtc) => currentUtc > SigningTokenExpiresAtUtc;

    public bool IsTokenExpiredForRole(string signerRole, DateTime currentUtc)
    {
        if (IsSignerAlreadySigned(signerRole))
        {
            return false;
        }

        return currentUtc > GetSigningTokenExpiresAtUtc(signerRole);
    }

    public bool AreAllPendingTokensExpired(DateTime currentUtc)
    {
        if (IsSigned() || IsCancelled())
        {
            return false;
        }

        if (!RequiresDualSignature())
        {
            return currentUtc > SigningTokenExpiresAtUtc;
        }

        var primaryPendingAndExpired = !HasPrimarySigned() && currentUtc > SigningTokenExpiresAtUtc;
        var secondaryPendingAndExpired = !HasSecondarySigned() && currentUtc > (SecondarySigningTokenExpiresAtUtc ?? SigningTokenExpiresAtUtc);
        var hasUnsignedParty = !HasPrimarySigned() || !HasSecondarySigned();

        return hasUnsignedParty &&
               (HasPrimarySigned() || primaryPendingAndExpired) &&
               (HasSecondarySigned() || secondaryPendingAndExpired);
    }

    public void IssueNewSigningToken(
        string signingTokenHash,
        DateTime signingTokenExpiresAtUtc,
        string? updatedMemberEmail = null,
        string? updatedSnapshotJson = null)
    {
        SigningTokenHash = signingTokenHash;
        SigningTokenExpiresAtUtc = signingTokenExpiresAtUtc;
        if (!HasAnyPartySigned())
        {
            Status = ElectronicContractStatus.PendingSignature;
        }
        else if (!IsSigned())
        {
            Status = ElectronicContractStatus.PartiallySigned;
        }

        if (!string.IsNullOrWhiteSpace(updatedMemberEmail))
        {
            MemberEmail = updatedMemberEmail.Trim();
        }

        if (!string.IsNullOrWhiteSpace(updatedSnapshotJson) && !HasAnyPartySigned())
        {
            ContractSnapshotJson = updatedSnapshotJson;
        }
    }

    public void IssueNewSecondarySigningToken(
        string secondarySigningTokenHash,
        DateTime secondarySigningTokenExpiresAtUtc,
        string? updatedSecondaryMemberEmail = null,
        string? updatedSnapshotJson = null)
    {
        SecondarySigningTokenHash = secondarySigningTokenHash;
        SecondarySigningTokenExpiresAtUtc = secondarySigningTokenExpiresAtUtc;
        if (!HasAnyPartySigned())
        {
            Status = ElectronicContractStatus.PendingSignature;
        }
        else if (!IsSigned())
        {
            Status = ElectronicContractStatus.PartiallySigned;
        }

        if (!string.IsNullOrWhiteSpace(updatedSecondaryMemberEmail))
        {
            SecondaryMemberEmail = updatedSecondaryMemberEmail.Trim();
        }

        if (!string.IsNullOrWhiteSpace(updatedSnapshotJson) && !HasAnyPartySigned())
        {
            ContractSnapshotJson = updatedSnapshotJson;
        }
    }

    public void RecordPrimarySignature(
        DateTime signedAtUtc,
        DateTime otpVerifiedAtUtc,
        string customerSignatureStoragePath,
        string? signerIpAddress,
        string? signerUserAgent)
    {
        PrimarySignedAtUtc = signedAtUtc;
        OtpVerifiedAtUtc = otpVerifiedAtUtc;
        CustomerSignatureStoragePath = customerSignatureStoragePath;
        SignerIpAddress = signerIpAddress;
        SignerUserAgent = signerUserAgent;

        if (RequiresDualSignature() && !HasSecondarySigned())
        {
            Status = ElectronicContractStatus.PartiallySigned;
        }
    }

    public void RecordSecondarySignature(
        DateTime signedAtUtc,
        DateTime otpVerifiedAtUtc,
        string secondarySignatureStoragePath,
        string? signerIpAddress,
        string? signerUserAgent)
    {
        SecondarySignedAtUtc = signedAtUtc;
        SecondaryOtpVerifiedAtUtc = otpVerifiedAtUtc;
        SecondarySignatureStoragePath = secondarySignatureStoragePath;
        SecondarySignerIpAddress = signerIpAddress;
        SecondarySignerUserAgent = signerUserAgent;

        if (RequiresDualSignature() && !HasPrimarySigned())
        {
            Status = ElectronicContractStatus.PartiallySigned;
        }
    }

    public void MarkSigned(
        DateTime signedAtUtc,
        DateTime otpVerifiedAtUtc,
        string customerSignatureStoragePath,
        string signedPdfStoragePath,
        string documentHashSha256,
        string certificateSubject,
        string certificateIssuer,
        string certificateThumbprint,
        string certificateSerialNumber,
        string signatureAlgorithm,
        string? signerIpAddress,
        string? signerUserAgent)
    {
        Status = ElectronicContractStatus.Signed;
        SignedAtUtc = signedAtUtc;
        PrimarySignedAtUtc ??= signedAtUtc;
        OtpVerifiedAtUtc ??= otpVerifiedAtUtc;
        CustomerSignatureStoragePath ??= customerSignatureStoragePath;
        SignedPdfStoragePath = signedPdfStoragePath;
        DocumentHashSha256 = documentHashSha256;
        CertificateSubject = certificateSubject;
        CertificateIssuer = certificateIssuer;
        CertificateThumbprint = certificateThumbprint;
        CertificateSerialNumber = certificateSerialNumber;
        SignatureAlgorithm = signatureAlgorithm;
        SignerIpAddress ??= signerIpAddress;
        SignerUserAgent ??= signerUserAgent;
    }

    public void MarkSealedDualSigned(
        DateTime sealedAtUtc,
        string signedPdfStoragePath,
        string documentHashSha256,
        string certificateSubject,
        string certificateIssuer,
        string certificateThumbprint,
        string certificateSerialNumber,
        string signatureAlgorithm)
    {
        Status = ElectronicContractStatus.Signed;
        SignedAtUtc = sealedAtUtc;
        SignedPdfStoragePath = signedPdfStoragePath;
        DocumentHashSha256 = documentHashSha256;
        CertificateSubject = certificateSubject;
        CertificateIssuer = certificateIssuer;
        CertificateThumbprint = certificateThumbprint;
        CertificateSerialNumber = certificateSerialNumber;
        SignatureAlgorithm = signatureAlgorithm;
    }

    public void MarkExpired()
    {
        if (!IsSigned() && !IsCancelled() && !HasAnyPartySigned())
        {
            Status = ElectronicContractStatus.Expired;
        }
    }

    public void MarkCancelled()
    {
        if (!IsSigned())
        {
            Status = ElectronicContractStatus.Cancelled;
        }
    }
}
