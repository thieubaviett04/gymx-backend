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
    public DateTime? SignedAtUtc { get; set; }
    public string? SignerIpAddress { get; set; }
    public string? SignerUserAgent { get; set; }
    public bool HasSignedPdf { get; set; }
    public string? DocumentHashSha256 { get; set; }
    public string? CertificateSubject { get; set; }
    public string? CertificateIssuer { get; set; }
    public string? CertificateThumbprint { get; set; }
    public string? CertificateSerialNumber { get; set; }
    public string? SignatureAlgorithm { get; set; }
    public string? VerifyUrl { get; set; }
}
