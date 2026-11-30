namespace GymX.Domain.Constants;

public static class PaymentMethodType
{
    public const string Cash = "CASH";
    public const string VietQr = "VIETQR";

    public static readonly IReadOnlyCollection<string> All =
    [
        Cash,
        VietQr
    ];

    public static bool IsValid(string? method)
        => !string.IsNullOrWhiteSpace(method) && All.Contains(method.Trim().ToUpperInvariant());
}
