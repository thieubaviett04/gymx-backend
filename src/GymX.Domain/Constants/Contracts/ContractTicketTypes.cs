namespace GymX.Domain.Constants.Contracts;

public static class ContractTicketTypes
{
    public const string Renewal = "RENEWAL";
    public const string Freeze = "FREEZE";
    public const string Transfer = "TRANSFER";
    public const string Cancellation = "CANCELLATION";
}

public static class RenewalTypeConstants
{
    public const string FromOldExpiry = "FROM_OLD_EXPIRY";
    public const string FromToday = "FROM_TODAY";
}

public static class TransferFeePayer
{
    public const string Sender = "SENDER";
    public const string Recipient = "RECIPIENT";
}
