namespace GymX.Domain.Constants;

public static class MemberViolationStatus
{
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";

    public static readonly string[] All = [Pending, Approved, Rejected];

    public static bool IsValid(string? status) =>
        !string.IsNullOrWhiteSpace(status) &&
        All.Contains(status.Trim().ToUpperInvariant());
}

public static class MemberViolationPolicy
{
    public const int DefaultWarningThreshold = 1;
    public const string ViolationSuspendReasonPrefix = "Tạm ngưng dịch vụ ";
    public const string None = "NONE";
    public const string Warning = "WARNING";
    public const string Fine = "FINE";
    public const string Suspend = "SUSPEND";
    public const string Ban = "BAN";

    public static readonly string[] All = [Warning, Fine, Suspend, Ban];

    public static bool IsValid(string? policy) =>
        !string.IsNullOrWhiteSpace(policy) &&
        All.Contains(policy.Trim().ToUpperInvariant());

    public static string ResolveEscalatedPolicy(int previousApprovedCount)
    {
        if (previousApprovedCount < DefaultWarningThreshold)
        {
            return Warning;
        }

        if (previousApprovedCount == DefaultWarningThreshold)
        {
            return Suspend;
        }

        return Ban;
    }
}
