using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;

namespace GymX.Domain.Entities.Contracts;

public class ElectronicContract : EntityAuditBase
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
    public DateTime? SignedAtUtc { get; private set; }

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
        DateTime signingTokenExpiresAtUtc)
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
            SigningTokenExpiresAtUtc = signingTokenExpiresAtUtc
        };
    }

    public bool IsSigned() => string.Equals(Status, ElectronicContractStatus.Signed, StringComparison.OrdinalIgnoreCase);

    public bool IsCancelled() => string.Equals(Status, ElectronicContractStatus.Cancelled, StringComparison.OrdinalIgnoreCase);

    public bool IsTokenExpired(DateTime currentUtc) => currentUtc > SigningTokenExpiresAtUtc;

    public void IssueNewSigningToken(
        string signingTokenHash,
        DateTime signingTokenExpiresAtUtc,
        string? updatedMemberEmail = null,
        string? updatedSnapshotJson = null)
    {
        SigningTokenHash = signingTokenHash;
        SigningTokenExpiresAtUtc = signingTokenExpiresAtUtc;
        Status = ElectronicContractStatus.PendingSignature;

        if (!string.IsNullOrWhiteSpace(updatedMemberEmail))
        {
            MemberEmail = updatedMemberEmail.Trim();
        }

        if (!string.IsNullOrWhiteSpace(updatedSnapshotJson))
        {
            ContractSnapshotJson = updatedSnapshotJson;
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
        OtpVerifiedAtUtc = otpVerifiedAtUtc;
        CustomerSignatureStoragePath = customerSignatureStoragePath;
        SignedPdfStoragePath = signedPdfStoragePath;
        DocumentHashSha256 = documentHashSha256;
        CertificateSubject = certificateSubject;
        CertificateIssuer = certificateIssuer;
        CertificateThumbprint = certificateThumbprint;
        CertificateSerialNumber = certificateSerialNumber;
        SignatureAlgorithm = signatureAlgorithm;
        SignerIpAddress = signerIpAddress;
        SignerUserAgent = signerUserAgent;
    }

    public void MarkExpired()
    {
        if (!IsSigned() && !IsCancelled())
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
