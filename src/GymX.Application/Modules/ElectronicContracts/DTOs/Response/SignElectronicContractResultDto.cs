namespace GymX.Application.Modules.ElectronicContracts.DTOs.Response;

public sealed class SignElectronicContractResultDto
{
    public Guid ContractId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime SignedAtUtc { get; set; }
    public string DocumentHashSha256 { get; set; } = string.Empty;
    public string CertificateSubject { get; set; } = string.Empty;
    public string CertificateIssuer { get; set; } = string.Empty;
    public string CertificateThumbprint { get; set; } = string.Empty;
    public string CertificateSerialNumber { get; set; } = string.Empty;
    public string SignatureAlgorithm { get; set; } = string.Empty;
    public string VerifyUrl { get; set; } = string.Empty;
    public bool EmailDelivered { get; set; }
}
