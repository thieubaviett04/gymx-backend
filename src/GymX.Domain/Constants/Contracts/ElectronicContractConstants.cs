namespace GymX.Domain.Constants.Contracts;

public static class ElectronicContractDocumentType
{
    public const string Registration = "REGISTRATION";
    public const string Renewal = "RENEWAL";
    public const string Freeze = "FREEZE";
    public const string Transfer = "TRANSFER";
    public const string Cancellation = "CANCELLATION";

    public static string? NormalizeSignableType(string? documentType)
    {
        if (string.IsNullOrWhiteSpace(documentType))
        {
            return null;
        }

        return documentType.Trim().ToUpperInvariant() switch
        {
            Registration => Registration,
            Renewal => Renewal,
            Transfer => Transfer,
            _ => null
        };
    }

    public static string GetDisplayName(string documentType) =>
        documentType.ToUpperInvariant() switch
        {
            Renewal => "Phụ lục gia hạn hợp đồng",
            Transfer => "Biên bản chuyển nhượng hợp đồng",
            _ => "Hợp đồng hội viên"
        };

    public static string GetCodeLabel(string documentType) =>
        documentType.ToUpperInvariant() switch
        {
            Renewal => "Số phụ lục",
            Transfer => "Số biên bản",
            _ => "Số hợp đồng"
        };

    public static string GetPdfFilePrefix(string documentType) =>
        documentType.ToUpperInvariant() switch
        {
            Renewal => "PhuLucGiaHan",
            Transfer => "BienBanChuyenNhuong",
            _ => "HopDong"
        };
}

public static class ElectronicContractStatus
{
    public const string PendingSignature = "PENDING_SIGNATURE";
    public const string PartiallySigned = "PARTIALLY_SIGNED";
    public const string Signed = "SIGNED";
    public const string Expired = "EXPIRED";
    public const string Cancelled = "CANCELLED";
}

public static class ElectronicContractSignerRole
{
    public const string Primary = "PRIMARY";
    public const string Secondary = "SECONDARY";

    public static string? NormalizeOptional(string? signerRole)
    {
        if (string.IsNullOrWhiteSpace(signerRole))
        {
            return null;
        }

        return signerRole.Trim().ToUpperInvariant() switch
        {
            Primary => Primary,
            Secondary => Secondary,
            _ => null
        };
    }
}

public static class ElectronicContractSignerRoleLabels
{
    public const string TransferPrimary = "Bên B — Bên chuyển nhượng";
    public const string TransferSecondary = "Bên C — Bên nhận chuyển nhượng";
}

public static class ElectronicContractVerificationMode
{
    public const string ContractCode = "CONTRACT_CODE";
    public const string PdfFile = "PDF_FILE";
}

public static class ElectronicContractVerificationStatus
{
    public const string Valid = "VALID";
    public const string ValidRecord = "VALID_RECORD";
    public const string NotFound = "NOT_FOUND";
    public const string UnsignedOrInvalid = "UNSIGNED_OR_INVALID";
    public const string Tampered = "TAMPERED";
    public const string UntrustedCertificate = "UNTRUSTED_CERTIFICATE";
    public const string HashMismatch = "HASH_MISMATCH";
}

public static class ElectronicContractDefaults
{
    public const string CurrentTemplateVersion = "v2.0";
    public const int SigningTokenExpirationHours = 48;
    public const int ResendLinkCooldownSeconds = 60;
    public const int OtpLength = 6;
    public const int OtpExpirationMinutes = 5;
    public const int OtpResendCooldownSeconds = 60;
    public const int OtpMaxFailedAttempts = 5;
    public const int MaxSignatureImageBytes = 2 * 1024 * 1024;
    public const int MaxVerifyPdfBytes = 15 * 1024 * 1024;
    public const string SignatureAlgorithm = "SHA256withRSA (PAdES/PKCS#7)";
    public const string PdfContentType = "application/pdf";
    public const string SystemActorName = "System";
}
