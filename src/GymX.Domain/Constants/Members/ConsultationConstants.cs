namespace GymX.Domain.Constants;

public static class ConsultationStatus
{
    public const string Pending = "PENDING";
    public const string Confirmed = "CONFIRMED";
    public const string Rejected = "REJECTED";

    public static readonly string[] All = [Pending, Confirmed, Rejected];
    public static readonly string[] PendingAliases = [Pending, "NEW"];
    public static readonly string[] ConfirmedAliases = [Confirmed, "CONTACTED", "CONVERTED"];
    public static readonly string[] RejectedAliases = [Rejected, "CANCELLED"];

    public static string Normalize(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return string.Empty;
        }

        var upper = status.Trim().ToUpperInvariant();
        if (PendingAliases.Contains(upper))
        {
            return Pending;
        }

        if (ConfirmedAliases.Contains(upper))
        {
            return Confirmed;
        }

        if (RejectedAliases.Contains(upper))
        {
            return Rejected;
        }

        return upper;
    }

    public static bool IsValid(string? status) =>
        All.Contains(Normalize(status));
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

    public static string ResolveFromVietnamTime(DateTime vietnamDateTime)
    {
        var minutes = vietnamDateTime.Hour * 60 + vietnamDateTime.Minute;
        if (minutes < 11 * 60 + 30)
        {
            return Morning;
        }

        if (minutes < 17 * 60)
        {
            return Afternoon;
        }

        return Evening;
    }
}

public static class ConsultationSource
{
    public const string Website = CustomerSource.Website;
    public const string AiAssistant = CustomerSource.AiAssistant;

    public static readonly string[] All = [Website, AiAssistant];

    public static string Normalize(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return Website;
        }

        var upper = source.Trim().ToUpperInvariant();
        return All.Contains(upper) ? upper : Website;
    }
}
