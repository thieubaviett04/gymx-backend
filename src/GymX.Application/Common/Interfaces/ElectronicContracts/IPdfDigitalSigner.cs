namespace GymX.Application.Common.Interfaces.ElectronicContracts;

public sealed record DigitalSignatureMetadata(
    string CertificateSubject,
    string CertificateIssuer,
    string CertificateThumbprint,
    string CertificateSerialNumber,
    string SignatureAlgorithm);

public sealed record SignedPdfResult(
    byte[] SignedPdfBytes,
    string DocumentHashSha256,
    DigitalSignatureMetadata Metadata);

public sealed record PdfSignatureVerificationResult(
    bool HasDigitalSignature,
    bool IsCryptographicallyValid,
    bool MatchesConfiguredCertificate,
    string ComputedHashSha256,
    string? SignerName,
    string? CertificateSubject,
    string? CertificateIssuer,
    string? CertificateThumbprint,
    string? CertificateSerialNumber,
    DateTime? SignedAtUtc,
    string? FailureReason);

public interface IPdfDigitalSigner
{
    DigitalSignatureMetadata GetActiveCertificateMetadata();
    SignedPdfResult SignPdf(byte[] unsignedPdfBytes, string contractNumber, string reason, string location);
    PdfSignatureVerificationResult VerifyPdf(byte[] pdfBytes);
    string ComputeSha256Hex(byte[] contentBytes);
}
