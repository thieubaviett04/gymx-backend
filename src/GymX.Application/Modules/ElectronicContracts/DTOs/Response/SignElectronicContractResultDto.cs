using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Contracts;

namespace GymX.Application.Modules.ElectronicContracts.DTOs.Response;

public sealed class SignElectronicContractResultDto
{
    public Guid ContractId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string DocumentType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string SignerRole { get; set; } = string.Empty;
    public bool IsFullySigned { get; set; }
    public DateTime? PrimarySignedAtUtc { get; set; }
    public DateTime? SecondarySignedAtUtc { get; set; }
    public DateTime SignedAtUtc { get; set; }
    public string DocumentHashSha256 { get; set; } = string.Empty;
    public string CertificateSubject { get; set; } = string.Empty;
    public string CertificateIssuer { get; set; } = string.Empty;
    public string CertificateThumbprint { get; set; } = string.Empty;
    public string CertificateSerialNumber { get; set; } = string.Empty;
    public string SignatureAlgorithm { get; set; } = string.Empty;
    public string VerifyUrl { get; set; } = string.Empty;
    public bool EmailDelivered { get; set; }

    public static SignElectronicContractResultDto FromEntity(
        ElectronicContract contract,
        string signerRole,
        string verifyUrl,
        DateTime fallbackUtc,
        bool emailDelivered) => new()
    {
        ContractId = contract.Id,
        ContractNumber = contract.ContractNumber,
        DocumentType = contract.DocumentType,
        Status = contract.Status,
        SignerRole = signerRole,
        IsFullySigned = contract.IsSigned(),
        PrimarySignedAtUtc = contract.PrimarySignedAtUtc,
        SecondarySignedAtUtc = contract.SecondarySignedAtUtc,
        SignedAtUtc = contract.GetEffectiveSignedAtUtc(signerRole, fallbackUtc),
        DocumentHashSha256 = contract.DocumentHashSha256 ?? string.Empty,
        CertificateSubject = contract.CertificateSubject ?? string.Empty,
        CertificateIssuer = contract.CertificateIssuer ?? string.Empty,
        CertificateThumbprint = contract.CertificateThumbprint ?? string.Empty,
        CertificateSerialNumber = contract.CertificateSerialNumber ?? string.Empty,
        SignatureAlgorithm = contract.SignatureAlgorithm ?? ElectronicContractDefaults.SignatureAlgorithm,
        VerifyUrl = verifyUrl,
        EmailDelivered = emailDelivered
    };
}
