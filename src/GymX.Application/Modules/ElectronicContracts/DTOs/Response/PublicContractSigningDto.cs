using GymX.Application.Common.Interfaces.ElectronicContracts;

namespace GymX.Application.Modules.ElectronicContracts.DTOs.Response;

public sealed class PublicContractSigningDto
{
    public Guid ContractId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string SignerRole { get; set; } = string.Empty;
    public bool RequiresDualSignature { get; set; }
    public bool CurrentPartySigned { get; set; }
    public DateTime? PrimarySignedAtUtc { get; set; }
    public DateTime? SecondarySignedAtUtc { get; set; }
    public string MaskedMemberEmail { get; set; } = string.Empty;
    public DateTime SigningTokenExpiresAtUtc { get; set; }
    public bool IsExpired { get; set; }
    public bool IsSigned { get; set; }
    public DateTime? SignedAtUtc { get; set; }
    public string? DocumentHashSha256 { get; set; }
    public string? CertificateSubject { get; set; }
    public string? CertificateSerialNumber { get; set; }
    public string? VerifyUrl { get; set; }
    public ElectronicContractSnapshot? Snapshot { get; set; }
}
