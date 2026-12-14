namespace GymX.Domain.Constants.Contracts;

public static class ElectronicContractDocumentType
{
    public const string Registration = "REGISTRATION";
    public const string Renewal = "RENEWAL";
    public const string Freeze = "FREEZE";
    public const string Transfer = "TRANSFER";
    public const string Cancellation = "CANCELLATION";
}

public static class ElectronicContractStatus
{
    public const string PendingSignature = "PENDING_SIGNATURE";
    public const string Signed = "SIGNED";
    public const string Expired = "EXPIRED";
    public const string Cancelled = "CANCELLED";
}

public static class ElectronicContractDefaults
{
    public const string CurrentTemplateVersion = "v2.0";
    public const int SigningTokenExpirationHours = 48;
    public const int OtpLength = 6;
    public const int OtpExpirationMinutes = 5;
    public const int OtpResendCooldownSeconds = 60;
    public const int OtpMaxFailedAttempts = 5;
    public const int MaxSignatureImageBytes = 2 * 1024 * 1024;
    public const int MaxVerifyPdfBytes = 15 * 1024 * 1024;
    public const string SignatureAlgorithm = "SHA256withRSA (PAdES/PKCS#7)";
}
