using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;

namespace GymX.Domain.Entities.Members;

public class MemberPackageCancellationHistory : EntityAuditBase
{
    public string TicketCode { get; private set; } = string.Empty;
    public Guid MemberPackageId { get; private set; }
    public Guid MemberId { get; private set; }
    public DateOnly CancelDate { get; private set; }
    public decimal TotalPaidSnapshot { get; private set; }
    public decimal UsedValueSnapshot { get; private set; }
    public decimal CancelFee { get; private set; }
    public decimal RefundAmount { get; private set; }
    public DateOnly? RefundDate { get; private set; }
    public string? RefundPaymentMethod { get; private set; }
    public Guid? ExpenseId { get; private set; }
    public string? Reason { get; private set; }
    public string? Note { get; private set; }
    public string PreviousPackageStatus { get; private set; } = string.Empty;
    public string Status { get; private set; } = CancellationTicketStatus.Active;
    public Guid? SalesEmployeeId { get; private set; }
    public string? CreatedByName { get; private set; }
    public DateTime? RevokedAt { get; private set; }
    public string? RevokedByName { get; private set; }
    public string? RevokeReason { get; private set; }

    protected MemberPackageCancellationHistory() { }

    public static MemberPackageCancellationHistory Create(
        string ticketCode,
        Guid memberPackageId,
        Guid memberId,
        DateOnly cancelDate,
        decimal totalPaidSnapshot,
        decimal usedValueSnapshot,
        decimal cancelFee,
        decimal refundAmount,
        DateOnly? refundDate,
        string? refundPaymentMethod,
        Guid? expenseId,
        string? reason,
        string? note,
        string previousPackageStatus,
        string? createdByName = null,
        Guid? salesEmployeeId = null)
    {
        return new MemberPackageCancellationHistory
        {
            TicketCode = ticketCode,
            MemberPackageId = memberPackageId,
            MemberId = memberId,
            CancelDate = cancelDate,
            TotalPaidSnapshot = totalPaidSnapshot,
            UsedValueSnapshot = usedValueSnapshot,
            CancelFee = cancelFee,
            RefundAmount = refundAmount,
            RefundDate = refundDate,
            RefundPaymentMethod = refundPaymentMethod,
            ExpenseId = expenseId,
            Reason = reason,
            Note = note,
            PreviousPackageStatus = previousPackageStatus,
            Status = CancellationTicketStatus.Active,
            SalesEmployeeId = salesEmployeeId,
            CreatedByName = createdByName
        };
    }

    public static decimal CalculateMaxRefundable(decimal totalPaid, decimal cancelFee) =>
        Math.Max(0m, totalPaid - cancelFee);

    public static decimal CalculateNetCollectableFee(
        decimal totalPaid,
        decimal usedValue,
        decimal cancelFee,
        decimal refundAmount)
    {
        if (cancelFee <= 0m || refundAmount > 0m)
            return 0m;

        var remainingValue = Math.Max(0m, totalPaid - usedValue);
        return Math.Max(0m, cancelFee - remainingValue);
    }

    public void UpdateDetails(decimal cancelFee, decimal refundAmount, DateOnly? refundDate, string? reason, string? note)
    {
        CancelFee = cancelFee;
        RefundAmount = refundAmount;
        RefundDate = refundDate;
        Reason = reason;
        Note = note;
    }

    public void Revoke(string? revokedByName = null, string? revokeReason = null)
    {
        Status = CancellationTicketStatus.Revoked;
        RevokedAt ??= DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(revokedByName)) RevokedByName = revokedByName;
        if (!string.IsNullOrWhiteSpace(revokeReason)) RevokeReason = revokeReason;
    }

    public void SoftDelete()
    {
        Status = CancellationTicketStatus.Deleted;
    }
}
