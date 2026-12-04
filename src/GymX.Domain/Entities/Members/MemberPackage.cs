using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Packages;

namespace GymX.Domain.Entities.Members;

public class MemberPackage : EntityAuditBase
{
    public Guid MemberId { get; private set; }
    public virtual Member? Member { get; private set; }

    public Guid PackageId { get; private set; }
    public virtual Package? Package { get; private set; }
    public decimal PriceAtPurchase { get; private set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int? RemainingCheckins { get; set; }
    public int? TotalSessions { get; set; }
    public int? UsedSessions { get; set; }
    public string Status { get; set; } = MemberPackageStatus.PendingPayment;
    public Guid? RegisteredBy { get; set; }
    public Guid? TrainerId { get; set; }
    public string? ContractNumber { get; set; }
    public DateOnly? ContractDate { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public int BonusMonths { get; set; }
    public int BonusDays { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public DateOnly? CustomerSignedDate { get; set; }
    public string? Terms { get; set; }
    public DateOnly? FreezeStartDate { get; set; }
    public decimal? FreezeFee { get; set; }
    public string? LastTicketCode { get; set; }
    public decimal? TransferFee { get; set; }
    public string? FeePayer { get; set; }

    public DateOnly? SuspendedUntil { get; set; }
    public string? SuspendedReason { get; set; }
    public Guid? TransferredToMemberId { get; set; }
    public DateTime? TransferredAt { get; set; }
    public string? NoteForAdmin { get; set; }

    public string? BranchName { get; set; }
    public string? CouponCode { get; set; }
    public string? PromotionName { get; set; }
    public int BonusSessions { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public string? CompanyTaxCode { get; private set; }
    public string? CompanyName { get; private set; }
    public string? CompanyAddress { get; private set; }
    public string? CompanyEmail { get; private set; }
    public DateOnly? ExpectedStartDate { get; private set; }
    public DateTime? ActivatedAt { get; private set; }
    public DateTime? ExpiredAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }
    public string? CancelledByName { get; private set; }

    protected MemberPackage() { }

    public static MemberPackage Create(Guid memberId, Guid packageId, decimal priceAtPurchase, DateOnly startDate, DateOnly endDate, int? remainingCheckins, Guid? registeredBy, int? totalSessions = null, Guid? trainerId = null)
    {
        return new MemberPackage
        {
            MemberId = memberId,
            PackageId = packageId,
            PriceAtPurchase = priceAtPurchase,
            StartDate = startDate,
            EndDate = endDate,
            RemainingCheckins = remainingCheckins,
            TotalSessions = totalSessions ?? remainingCheckins,
            RegisteredBy = registeredBy,
            TrainerId = trainerId,
            UsedSessions = 0,
            Status = MemberPackageStatus.PendingPayment
        };
    }

    public void AssignTrainer(Guid? trainerId)
    {
        TrainerId = trainerId;
    }

    public void SetContractMetadata(
        string? contractNumber,
        DateOnly? contractDate,
        decimal discountPercent,
        decimal discountAmount,
        int bonusMonths,
        int bonusDays,
        Guid? salesEmployeeId,
        DateOnly? customerSignedDate,
        string? terms,
        string? noteForAdmin)
    {
        ContractNumber = contractNumber;
        ContractDate = contractDate;
        DiscountPercent = discountPercent;
        DiscountAmount = discountAmount;
        BonusMonths = bonusMonths;
        BonusDays = bonusDays;
        SalesEmployeeId = salesEmployeeId;
        CustomerSignedDate = customerSignedDate;
        Terms = terms;
        NoteForAdmin = noteForAdmin;
    }

    public void SetPricingExtras(
        string? couponCode,
        string? promotionName,
        int bonusSessions,
        bool applyVat,
        decimal vatPercent,
        decimal vatAmount)
    {
        CouponCode = couponCode;
        PromotionName = promotionName;
        BonusSessions = bonusSessions;
        ApplyVat = applyVat;
        VatPercent = vatPercent;
        VatAmount = vatAmount;
    }

    public void Activate()
    {
        if (Status != MemberPackageStatus.Suspended)
        {
            Status = MemberPackageStatus.Active;
        }
        ActivatedAt ??= DateTime.UtcNow;
    }

    public void Expire()
    {
        Status = MemberPackageStatus.Expired;
        ExpiredAt ??= DateTime.UtcNow;
    }

    public void Cancel(string? reason = null, string? cancelledByName = null)
    {
        Status = MemberPackageStatus.Cancelled;
        CancelledAt ??= DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason)) CancelReason = reason;
        if (!string.IsNullOrWhiteSpace(cancelledByName)) CancelledByName = cancelledByName;
    }

    public void RevokeCancel(string previousStatus)
    {
        Status = string.IsNullOrWhiteSpace(previousStatus) ? MemberPackageStatus.Active : previousStatus;
        CancelledAt = null;
        CancelReason = null;
        CancelledByName = null;
    }

    public void AdjustDatesForFreeze(int addedDays)
    {
        if (addedDays != 0)
        {
            EndDate = EndDate.AddDays(addedDays);
        }
    }

    public void SetExpectedStartDate(DateOnly expectedStartDate, string status)
    {
        ExpectedStartDate = expectedStartDate;
        Status = status;
    }

    public void AdjustDebtTransferTo(decimal newPriceAtPurchase)
    {
        PriceAtPurchase = newPriceAtPurchase;
    }

    public void Suspend(DateOnly suspendedUntil, string? reason, DateOnly? freezeStartDate = null, decimal? freezeFee = null, string? ticketCode = null, string? note = null)
    {
        Status = MemberPackageStatus.Suspended;
        FreezeStartDate = freezeStartDate;
        SuspendedUntil = suspendedUntil;
        SuspendedReason = reason;
        FreezeFee = freezeFee;
        if (!string.IsNullOrWhiteSpace(ticketCode)) LastTicketCode = ticketCode;
        if (!string.IsNullOrWhiteSpace(note)) NoteForAdmin = note;
    }

    public void Reinstate(int extensionDays = 0)
    {
        if (Status != MemberPackageStatus.Suspended)
        {
            Status = MemberPackageStatus.Active;
        }
        if (extensionDays > 0)
        {
            EndDate = EndDate.AddDays(extensionDays);
        }
        SuspendedUntil = null;
        SuspendedReason = null;
    }

    public void TransferTo(Guid targetMemberId, decimal? transferFee = null, string? feePayer = null, string? ticketCode = null, string? note = null)
    {
        Status = MemberPackageStatus.TransferredOut;
        TransferredToMemberId = targetMemberId;
        TransferredAt = DateTime.UtcNow;
        TransferFee = transferFee;
        FeePayer = feePayer;
        if (!string.IsNullOrWhiteSpace(ticketCode)) LastTicketCode = ticketCode;
        if (!string.IsNullOrWhiteSpace(note)) NoteForAdmin = note;
    }

    public void RevokeTransfer()
    {
        if (Status != MemberPackageStatus.Suspended)
        {
            Status = MemberPackageStatus.Active;
        }
        TransferredToMemberId = null;
        TransferredAt = null;
        TransferFee = null;
        FeePayer = null;
        LastTicketCode = null;
    }

    public void RecordRenewalMetadata(string? ticketCode, string? note)
    {
        if (!string.IsNullOrWhiteSpace(ticketCode)) LastTicketCode = ticketCode;
        if (!string.IsNullOrWhiteSpace(note)) NoteForAdmin = note;
    }

    public void Renew(DateOnly newEndDate, int? additionalSessions, decimal priceAtRenewal, decimal vatAtRenewal = 0m, string? targetStatus = null)
    {
        EndDate = newEndDate;
        PriceAtPurchase = Math.Max(0m, PriceAtPurchase + priceAtRenewal);
        VatAmount = Math.Max(0m, VatAmount + vatAtRenewal);
        if (additionalSessions.HasValue)
        {
            RemainingCheckins = Math.Max(0, (RemainingCheckins ?? 0) + additionalSessions.Value);
            TotalSessions = Math.Max(0, (TotalSessions ?? 0) + additionalSessions.Value);
        }
        if (!string.IsNullOrWhiteSpace(targetStatus))
        {
            Status = targetStatus;
        }
        else if (Status != MemberPackageStatus.Suspended)
        {
            Status = MemberPackageStatus.Active;
        }
    }

    public void DeductCheckin()
    {
        if (RemainingCheckins.HasValue && RemainingCheckins.Value > 0)
        {
            RemainingCheckins--;
            UsedSessions = (UsedSessions ?? 0) + 1;
        }
    }
}
