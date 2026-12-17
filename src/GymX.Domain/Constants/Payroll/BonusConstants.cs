namespace GymX.Domain.Constants.Payroll;

public static class PayrollBonusTypes
{
    public const string Kpi = "KPI";
    public const string Holiday = "HOLIDAY";

    public static readonly IReadOnlyList<string> All = [Kpi, Holiday];

    public static string Normalize(string? bonusType)
    {
        if (string.IsNullOrWhiteSpace(bonusType))
        {
            return Kpi;
        }

        var normalized = bonusType.Trim().ToUpperInvariant();
        return normalized == Holiday ? Holiday : Kpi;
    }

    public static bool IsValid(string? bonusType)
    {
        if (string.IsNullOrWhiteSpace(bonusType))
        {
            return false;
        }

        var normalized = bonusType.Trim().ToUpperInvariant();
        return normalized == Kpi || normalized == Holiday;
    }

    public static string GetDefaultReason(string? bonusType)
    {
        return Normalize(bonusType) == Holiday ? "Thưởng lễ tết" : "Thưởng KPI";
    }
}

public static class PayrollBonusTargetTypes
{
    public const string Individual = "INDIVIDUAL";
    public const string All = "ALL";
    public const string ByPosition = "BY_POSITION";
}
