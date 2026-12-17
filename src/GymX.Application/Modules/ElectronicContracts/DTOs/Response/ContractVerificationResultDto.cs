namespace GymX.Application.Modules.ElectronicContracts.DTOs.Response;

public sealed class ContractVerificationResultDto
{
    public bool IsValid { get; set; }
    public string VerificationMode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool HasDigitalSignature { get; set; }
    public bool IsCryptographicallyValid { get; set; }
    public bool MatchesConfiguredCertificate { get; set; }
    public bool MatchesDatabaseRecord { get; set; }
    public string? ComputedHashSha256 { get; set; }
    public string? StoredHashSha256 { get; set; }
    public string? ContractNumber { get; set; }
    public string? DocumentType { get; set; }
    public string? MemberFullName { get; set; }
    public string? SecondaryMemberFullName { get; set; }
    public string? PackageName { get; set; }
    public DateTime? SignedAtUtc { get; set; }
    public string? CertificateSubject { get; set; }
    public string? CertificateIssuer { get; set; }
    public string? CertificateThumbprint { get; set; }
    public string? CertificateSerialNumber { get; set; }
    public string? SignatureAlgorithm { get; set; }
}
