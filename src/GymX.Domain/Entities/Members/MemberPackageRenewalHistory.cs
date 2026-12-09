using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;

namespace GymX.Domain.Entities.Members;

public class MemberPackageRenewalHistory : EntityAuditBase
{
    public string TicketCode { get; private set; } = string.Empty;
    public Guid MemberPackageId { get; private set; }
    public Guid MemberId { get; private set; }
    public int RenewalNumber { get; private set; }
    public string RenewalType { get; private set; } = "FROM_OLD_EXPIRY";
    public DateOnly ExtensionDate { get; private set; }
    public DateOnly PreviousStartDate { get; private set; }
    public DateOnly NewStartDate { get; private set; }
    public DateOnly PreviousEndDate { get; private set; }
    public DateOnly NewEndDate { get; private set; }
    public int AddedMonths { get; private set; }
    public int AddedDays { get; private set; }
    public int AddedSessions { get; private set; }
    public decimal BasePrice { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public bool ApplyVat { get; private set; }
    public decimal VatPercent { get; private set; }
    public decimal VatAmount { get; private set; }
    public bool PriceIncludesVat { get; private set; }
    public decimal RenewalFee { get; private set; }
    public decimal TotalAmount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public string? PaymentMethod { get; private set; }
    public Guid? InvoiceId { get; private set; }
    public Guid? SalesEmployeeId { get; private set; }
    public string? ReceiptCode { get; private set; }
    public string? Note { get; private set; }
    public string PreviousPackageStatus { get; private set; } = string.Empty;
    public string Status { get; private set; } = RenewalTicketStatus.Active;
    public string? CreatedByName { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }
    public string? CancelledByName { get; private set; }

    protected MemberPackageRenewalHistory() { }

    public static MemberPackageRenewalHistory Create(
        string ticketCode,
        Guid memberPackageId,
        Guid memberId,
        int renewalNumber,
        string renewalType,
        DateOnly extensionDate,
        DateOnly previousStartDate,
        DateOnly newStartDate,
        DateOnly previousEndDate,
        DateOnly newEndDate,
        int addedMonths,
        int addedDays,
        int addedSessions,
        decimal basePrice,
        decimal discountPercent,
        decimal discountAmount,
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
        string? note,
        string previousPackageStatus,
        string status,
        string? createdByName = null)
    {
        return new MemberPackageRenewalHistory
        {
            TicketCode = ticketCode,
            MemberPackageId = memberPackageId,
            MemberId = memberId,
            RenewalNumber = renewalNumber,
            RenewalType = string.IsNullOrWhiteSpace(renewalType) ? "FROM_OLD_EXPIRY" : renewalType,
            ExtensionDate = extensionDate,
            PreviousStartDate = previousStartDate,
            NewStartDate = newStartDate,
            PreviousEndDate = previousEndDate,
            NewEndDate = newEndDate,
            AddedMonths = addedMonths,
            AddedDays = addedDays,
            AddedSessions = addedSessions,
            BasePrice = basePrice,
            DiscountPercent = discountPercent,
            DiscountAmount = discountAmount,
            ApplyVat = applyVat,
            VatPercent = vatPercent,
            VatAmount = vatAmount,
            PriceIncludesVat = priceIncludesVat,
            RenewalFee = totalAmount,
            TotalAmount = totalAmount,
            PaidAmount = paidAmount,
            PaymentMethod = paymentMethod,
            InvoiceId = invoiceId,
            SalesEmployeeId = salesEmployeeId,
            ReceiptCode = receiptCode,
            Note = note,
            PreviousPackageStatus = previousPackageStatus,
            Status = status,
            CreatedByName = createdByName
        };
    }

    public void AttachInvoice(Guid invoiceId)
    {
        InvoiceId = invoiceId;
    }

    public void MarkActive(decimal paidAmount)
    {
        PaidAmount = paidAmount;
        Status = RenewalTicketStatus.Active;
    }

    public void UpdateDetails(int addedMonths, int addedDays, int addedSessions, DateOnly extensionDate, DateOnly newEndDate, string? note)
    {
        AddedMonths = addedMonths;
        AddedDays = addedDays;
        AddedSessions = addedSessions;
        ExtensionDate = extensionDate;
        NewEndDate = newEndDate;
        Note = note;
    }

    public void Cancel(string? reason = null, string? cancelledByName = null)
    {
        Status = RenewalTicketStatus.Cancelled;
        CancelledAt ??= DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason)) CancelReason = reason;
        if (!string.IsNullOrWhiteSpace(cancelledByName)) CancelledByName = cancelledByName;
    }
}
