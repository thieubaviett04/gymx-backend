using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;

namespace GymX.Domain.Entities.Members;

public class MemberPackageFreezeHistory : EntityAuditBase
{
    public string TicketCode { get; private set; } = string.Empty;
    public Guid MemberPackageId { get; private set; }
    public Guid MemberId { get; private set; }
    public int FreezeNumber { get; private set; }
    public DateOnly FreezeStartDate { get; private set; }
    public DateOnly ResumeDate { get; private set; }
    public DateOnly? ActualResumeDate { get; private set; }
    public int FreezeMonths { get; private set; }
    public int FreezeDays { get; private set; }
    public int AddedExtensionDays { get; private set; }
    public decimal FreezeFee { get; private set; }
    public bool ApplyVat { get; private set; }
    public decimal VatPercent { get; private set; }
    public decimal VatAmount { get; private set; }
    public bool PriceIncludesVat { get; private set; }
    public decimal TotalAmount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public string? PaymentMethod { get; private set; }
    public Guid? InvoiceId { get; private set; }
    public Guid? SalesEmployeeId { get; private set; }
    public string? ReceiptCode { get; private set; }
    public string? Reason { get; private set; }
    public string? Note { get; private set; }
    public string Status { get; private set; } = FreezeTicketStatus.Active;
    public string? CreatedByName { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }
    public string? CancelledByName { get; private set; }

    protected MemberPackageFreezeHistory() { }

    public static MemberPackageFreezeHistory Create(
        string ticketCode,
        Guid memberPackageId,
        Guid memberId,
        int freezeNumber,
        DateOnly freezeStartDate,
        DateOnly resumeDate,
        int freezeMonths,
        int freezeDays,
        int addedExtensionDays,
        decimal freezeFee,
        bool applyVat,
        decimal vatPercent,
        decimal vatAmount,
        bool priceIncludesVat,
        decimal totalAmount,
        decimal paidAmount,
        string? paymentMethod,
        Guid? invoiceId,
        Guid? salesEmployeeId,
        string? receiptCode,
        string? reason,
        string? note,
        string status,
        string? createdByName = null)
    {
        return new MemberPackageFreezeHistory
        {
            TicketCode = ticketCode,
            MemberPackageId = memberPackageId,
            MemberId = memberId,
            FreezeNumber = freezeNumber,
            FreezeStartDate = freezeStartDate,
            ResumeDate = resumeDate,
            FreezeMonths = freezeMonths,
            FreezeDays = freezeDays > 0 ? freezeDays : Math.Max(0, resumeDate.DayNumber - freezeStartDate.DayNumber),
            AddedExtensionDays = addedExtensionDays,
            FreezeFee = freezeFee,
            ApplyVat = applyVat,
            VatPercent = vatPercent,
            VatAmount = vatAmount,
            PriceIncludesVat = priceIncludesVat,
            TotalAmount = totalAmount,
            PaidAmount = paidAmount,
            PaymentMethod = paymentMethod,
            InvoiceId = invoiceId,
            SalesEmployeeId = salesEmployeeId,
            ReceiptCode = receiptCode,
            Reason = reason,
            Note = note,
            Status = status,
            CreatedByName = createdByName
        };
    }

    public static (DateOnly ResumeDate, int FreezeDays) CalculateSchedule(
        DateOnly freezeStartDate,
        DateOnly? requestedResumeDate,
        int freezeMonths,
        int freezeDays)
    {
        var resumeDate = requestedResumeDate
            ?? (freezeMonths > 0
                ? freezeStartDate.AddMonths(freezeMonths).AddDays(Math.Max(0, freezeDays))
                : freezeStartDate.AddDays(Math.Max(1, freezeDays)));
        var totalDays = Math.Max(1, resumeDate.DayNumber - freezeStartDate.DayNumber);
        return (resumeDate, totalDays);
    }

    public static (decimal FeeBase, VatPricing Pricing) CalculateFeePricing(
        decimal? freezeFee,
        bool applyVat,
        decimal vatPercent,
        bool priceIncludesVat)
    {
        var feeBase = Math.Max(0m, freezeFee ?? 0m);
        var pricing = VatPricing.Calculate(feeBase, applyVat, vatPercent, priceIncludesVat);
        return (feeBase, pricing);
    }

    public static int CalculateDaysBetween(DateOnly startDate, DateOnly endDate) =>
        Math.Max(0, endDate.DayNumber - startDate.DayNumber);

    public int CalculateEffectiveFreezeDays(DateOnly? asOfDate = null) =>
        CalculateDaysBetween(FreezeStartDate, asOfDate ?? ActualResumeDate ?? ResumeDate);

    public void AttachInvoice(Guid invoiceId)
    {
        InvoiceId = invoiceId;
    }

    public void MarkActive(decimal paidAmount, int addedExtensionDays, string status)
    {
        PaidAmount = paidAmount;
        AddedExtensionDays = addedExtensionDays;
        Status = status;
    }

    public void Complete(DateOnly actualResumeDate)
    {
        ActualResumeDate = actualResumeDate;
        Status = actualResumeDate < ResumeDate
            ? FreezeTicketStatus.EarlyResumed
            : FreezeTicketStatus.Resumed;
    }

    public void UpdateDetails(DateOnly freezeStartDate, DateOnly resumeDate, int freezeMonths, int freezeDays, string? reason, string? note, int? addedExtensionDays = null)
    {
        FreezeStartDate = freezeStartDate;
        ResumeDate = resumeDate;
        FreezeMonths = freezeMonths;
        FreezeDays = freezeDays;
        Reason = reason;
        Note = note;
        if (addedExtensionDays.HasValue)
        {
            AddedExtensionDays = addedExtensionDays.Value;
        }
    }

    public void Cancel(string? reason = null, string? cancelledByName = null)
    {
        Status = FreezeTicketStatus.Cancelled;
        CancelledAt ??= DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason)) CancelReason = reason;
        if (!string.IsNullOrWhiteSpace(cancelledByName)) CancelledByName = cancelledByName;
    }

    public void RevokeCancel()
    {
        Status = FreezeTicketStatus.Active;
        CancelledAt = null;
        CancelReason = null;
        CancelledByName = null;
    }

    public void SoftDelete()
    {
        Status = FreezeTicketStatus.Deleted;
    }
}
