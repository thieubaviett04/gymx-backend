namespace GymX.Domain.Constants;

public static class PaymentMethodType
{
    public const string Cash = "CASH";
    public const string VietQr = "VIETQR";

    private static readonly HashSet<string> VietQrAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        VietQr,
        "ONLINE_GATEWAY",
        "QR",
        "QR_CODE",
        "PAYOS"
    };

    public static readonly IReadOnlyCollection<string> All =
    [
        Cash,
        VietQr
    ];

    public static bool IsValid(string? method)
        => !string.IsNullOrWhiteSpace(method) && All.Contains(method.Trim().ToUpperInvariant());

    public static bool IsOnlineGateway(string? paymentMethod)
        => !string.IsNullOrWhiteSpace(paymentMethod) &&
           VietQrAliases.Contains(paymentMethod.Trim());

    public static bool IsSupportedPaymentMethod(string? paymentMethod)
        => !string.IsNullOrWhiteSpace(paymentMethod) &&
           (string.Equals(paymentMethod.Trim(), Cash, StringComparison.OrdinalIgnoreCase)
            || VietQrAliases.Contains(paymentMethod.Trim()));

    public static string NormalizePaymentMethod(string? paymentMethod)
        => IsOnlineGateway(paymentMethod) ? VietQr : Cash;
}
