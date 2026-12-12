namespace GymX.Domain.Constants;

public static class ConsultationStatus
{
    public const string New = "NEW";
    public const string Contacted = "CONTACTED";
    public const string Converted = "CONVERTED";
    public const string Cancelled = "CANCELLED";

    public static readonly string[] All = [New, Contacted, Converted, Cancelled];

    public static bool IsValid(string? status) =>
        !string.IsNullOrWhiteSpace(status) &&
        All.Contains(status.Trim().ToUpperInvariant());
}

public static class ConsultationTimeSlot
{
    public const string Morning = "MORNING";
    public const string Afternoon = "AFTERNOON";
    public const string Evening = "EVENING";
    public const string Flexible = "FLEXIBLE";

    public static readonly string[] All = [Morning, Afternoon, Evening, Flexible];

    public static bool IsValid(string? timeSlot) =>
        !string.IsNullOrWhiteSpace(timeSlot) &&
        All.Contains(timeSlot.Trim().ToUpperInvariant());
}
