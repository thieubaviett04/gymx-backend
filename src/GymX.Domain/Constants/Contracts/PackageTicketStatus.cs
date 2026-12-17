namespace GymX.Domain.Constants.Contracts;

public static class RenewalTicketStatus
{
    public const string PendingSignature = "PENDING_SIGNATURE";
    public const string Active = "ACTIVE";
    public const string Scheduled = "SCHEDULED";
    public const string PendingPayment = "PENDING_PAYMENT";
    public const string Inactive = "INACTIVE";
    public const string Cancelled = "CANCELLED";
}

public static class FreezeTicketStatus
{
    public const string Active = "ACTIVE";
    public const string Scheduled = "SCHEDULED";
    public const string EarlyResumed = "EARLY_RESUMED";
    public const string Resumed = "RESUMED";
    public const string Completed = "COMPLETED";
    public const string PendingPayment = "PENDING_PAYMENT";
    public const string Cancelled = "CANCELLED";
    public const string Deleted = "DELETED";
}

public static class TransferTicketStatus
{
    public const string PendingSignature = "PENDING_SIGNATURE";
    public const string Approved = "APPROVED";
    public const string AutoApproved = "AUTO_APPROVED";
    public const string PendingPayment = "PENDING_PAYMENT";
    public const string Cancelled = "CANCELLED";
    public const string Deleted = "DELETED";
}

public static class CancellationTicketStatus
{
    public const string PendingPayment = "PENDING_PAYMENT";
    public const string Active = "ACTIVE";
    public const string Revoked = "REVOKED";
    public const string Deleted = "DELETED";
}
