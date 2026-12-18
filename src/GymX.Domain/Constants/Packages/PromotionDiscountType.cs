namespace GymX.Domain.Constants.Packages;

public static class PromotionDiscountType
{
    public const string Percent = "PERCENT";
    public const string Fixed = "FIXED";

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var normalized = value.Trim().ToUpperInvariant();
        return normalized is Percent or Fixed;
    }

    public static string Normalize(string? value)
        => string.IsNullOrWhiteSpace(value) ? Fixed : value.Trim().ToUpperInvariant();
}
