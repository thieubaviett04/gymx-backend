using GymX.Domain.Entities.Contracts;

namespace GymX.Application.Modules.ElectronicContracts.DTOs.Response;

public sealed class ElectronicContractSummaryDto
{
    public Guid Id { get; set; }
    public string DocumentType { get; set; } = string.Empty;
    public Guid ReferenceId { get; set; }
    public Guid MemberId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string TemplateVersion { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string MemberEmail { get; set; } = string.Empty;
    public DateTime SigningTokenExpiresAtUtc { get; set; }
    public string? SigningUrl { get; set; }
    public DateTime? OtpVerifiedAtUtc { get; set; }
    public DateTime? PrimarySignedAtUtc { get; set; }
    public DateTime? SignedAtUtc { get; set; }
    public string? SignerIpAddress { get; set; }
    public string? SignerUserAgent { get; set; }
    public bool RequiresDualSignature { get; set; }
    public Guid? SecondaryMemberId { get; set; }
    public string? SecondaryMemberEmail { get; set; }
    public DateTime? SecondarySigningTokenExpiresAtUtc { get; set; }
    public string? SecondarySigningUrl { get; set; }
    public DateTime? SecondaryOtpVerifiedAtUtc { get; set; }
    public DateTime? SecondarySignedAtUtc { get; set; }
    public bool HasSignedPdf { get; set; }
    public string? DocumentHashSha256 { get; set; }
    public string? CertificateSubject { get; set; }
    public string? CertificateIssuer { get; set; }
    public string? CertificateThumbprint { get; set; }
    public string? CertificateSerialNumber { get; set; }
    public string? SignatureAlgorithm { get; set; }
    public string? VerifyUrl { get; set; }

    public static ElectronicContractSummaryDto FromEntity(
        ElectronicContract contract,
        string verifyUrl,
        string? signingUrl = null,
        string? secondarySigningUrl = null) => new()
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
        PrimarySignedAtUtc = contract.PrimarySignedAtUtc,
        SignedAtUtc = contract.SignedAtUtc,
        SignerIpAddress = contract.SignerIpAddress,
        SignerUserAgent = contract.SignerUserAgent,
        RequiresDualSignature = contract.RequiresDualSignature(),
        SecondaryMemberId = contract.SecondaryMemberId,
        SecondaryMemberEmail = contract.SecondaryMemberEmail,
        SecondarySigningTokenExpiresAtUtc = contract.SecondarySigningTokenExpiresAtUtc,
        SecondarySigningUrl = secondarySigningUrl,
        SecondaryOtpVerifiedAtUtc = contract.SecondaryOtpVerifiedAtUtc,
        SecondarySignedAtUtc = contract.SecondarySignedAtUtc,
        HasSignedPdf = contract.IsSigned() && !string.IsNullOrWhiteSpace(contract.SignedPdfStoragePath),
        DocumentHashSha256 = contract.DocumentHashSha256,
        CertificateSubject = contract.CertificateSubject,
        CertificateIssuer = contract.CertificateIssuer,
        CertificateThumbprint = contract.CertificateThumbprint,
        CertificateSerialNumber = contract.CertificateSerialNumber,
        SignatureAlgorithm = contract.SignatureAlgorithm,
        VerifyUrl = verifyUrl
    };
}
