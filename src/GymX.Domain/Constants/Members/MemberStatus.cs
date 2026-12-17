namespace GymX.Domain.Constants;

public static class MemberStatus
{
    public const string Active = "ACTIVE";
    public const string Inactive = "INACTIVE";
    public const string Suspended = "SUSPENDED";
}

public static class CustomerSource
{
    public const string WalkIn = "WALK_IN";
    public const string Website = "WEBSITE";
    public const string AiAssistant = "AI_ASSISTANT";
    public const string Referral = "REFERRAL";

    public static readonly string[] All = [WalkIn, Website, AiAssistant, Referral];
}
