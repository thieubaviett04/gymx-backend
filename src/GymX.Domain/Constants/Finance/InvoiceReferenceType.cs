namespace GymX.Domain.Constants.Finance;

public static class InvoiceReferenceType
{
    public const string Package = "PACKAGE";
    public const string PtSession = "PT_SESSION";
    public const string DayTicket = "DAY_TICKET";
    public const string General = "GENERAL";

    public static readonly IReadOnlyCollection<string> All =
    [
        Package,
        PtSession,
        DayTicket,
        General
    ];

    public static bool IsValid(string type) => All.Contains(type);
}
