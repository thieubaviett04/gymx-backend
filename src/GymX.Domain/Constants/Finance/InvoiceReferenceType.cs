namespace GymX.Domain.Constants.Finance;

public static class InvoiceReferenceType
{
    public const string Package = "PACKAGE";
    public const string PtSession = "PT_SESSION";
    public const string DayTicket = "DAY_TICKET";
    public const string General = "GENERAL";
    public const string PackageRenewal = "PACKAGE_RENEWAL";
    public const string PackageFreeze = "PACKAGE_FREEZE";
    public const string PackageTransfer = "PACKAGE_TRANSFER";
    public const string PackageCancellation = "PACKAGE_CANCELLATION";

    public static readonly IReadOnlyCollection<string> All =
    [
        Package,
        PtSession,
        DayTicket,
        General,
        PackageRenewal,
        PackageFreeze,
        PackageTransfer,
        PackageCancellation
    ];

    public static bool IsValid(string type) => All.Contains(type);
}
