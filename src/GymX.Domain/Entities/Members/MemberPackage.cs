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
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public int? RemainingCheckins { get; private set; }
    public int? TotalSessions { get; private set; }
    public int? UsedSessions { get; private set; }
    public string Status { get; private set; } = MemberPackageStatus.PendingPayment;
    public Guid? RegisteredBy { get; private set; }
    public Guid? TrainerId { get; private set; }
    public string? ContractNumber { get; private set; }
    public DateOnly? ContractDate { get; private set; }
    public decimal DiscountPercent { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public int BonusMonths { get; private set; }
    public int BonusDays { get; private set; }
    public Guid? SalesEmployeeId { get; private set; }
    public DateOnly? CustomerSignedDate { get; private set; }
    public string? Terms { get; private set; }
    public DateOnly? FreezeStartDate { get; private set; }
    public decimal? FreezeFee { get; private set; }
    public string? LastTicketCode { get; private set; }
    public decimal? TransferFee { get; private set; }
    public string? FeePayer { get; private set; }

    public DateOnly? SuspendedUntil { get; private set; }
    public string? SuspendedReason { get; private set; }
    public Guid? TransferredToMemberId { get; private set; }
    public DateTime? TransferredAt { get; private set; }
    public string? NoteForAdmin { get; private set; }

    public string? BranchName { get; private set; }
    public string? CouponCode { get; private set; }
    public string? PromotionName { get; private set; }
    public int BonusSessions { get; private set; }
    public bool ApplyVat { get; private set; }
    public decimal VatPercent { get; private set; }
    public decimal VatAmount { get; private set; }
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

    public void MarkPendingSignature()
    {
        Status = MemberPackageStatus.PendingSignature;
        CustomerSignedDate = null;
    }

    public void MarkSignedAwaitingPayment(DateOnly signedDate)
    {
        CustomerSignedDate = signedDate;
        if (Status == MemberPackageStatus.PendingSignature)
        {
            Status = MemberPackageStatus.PendingPayment;
        }
    }

    public void UpdatePendingCommercialPackage(
        Guid packageId,
        Guid? trainerId,
        decimal effectivePrice,
        DateOnly startDate,
        DateOnly endDate,
        int? totalSessions)
    {
        if (Status != MemberPackageStatus.PendingSignature && Status != MemberPackageStatus.PendingPayment)
        {
            return;
        }

        PackageId = packageId;
        TrainerId = trainerId;
        PriceAtPurchase = Math.Max(0m, effectivePrice);
        StartDate = startDate;
        EndDate = endDate;
        TotalSessions = totalSessions;
        RemainingCheckins = totalSessions;
        UsedSessions = 0;
    }

    public void AssignTrainer(Guid? trainerId)
    {
        TrainerId = trainerId;
    }

    public void RescheduleStartDate(DateOnly newStartDate)
    {
        if (newStartDate == StartDate)
        {
            return;
        }

        var durationDays = (EndDate.ToDateTime(TimeOnly.MinValue) - StartDate.ToDateTime(TimeOnly.MinValue)).Days;
        if (durationDays < 0)
        {
            durationDays = 30;
        }

        StartDate = newStartDate;
        EndDate = newStartDate.AddDays(durationDays);
    }

    public void UpdateAdministrativeDetails(
        Guid? salesEmployeeId,
        bool hasSalesEmployee,
        DateOnly? contractDate,
        DateOnly? customerSignedDate,
        int? bonusMonths,
        int? bonusDays,
        int? bonusSessions,
        string? terms,
        string? note)
    {
        if (hasSalesEmployee)
        {
            SalesEmployeeId = salesEmployeeId == Guid.Empty ? null : salesEmployeeId;
        }

        if (contractDate.HasValue)
        {
            ContractDate = contractDate.Value;
        }

        if (customerSignedDate.HasValue)
        {
            CustomerSignedDate = customerSignedDate.Value;
        }

        if (bonusMonths.HasValue)
        {
            BonusMonths = Math.Max(0, bonusMonths.Value);
        }

        if (bonusDays.HasValue)
        {
            BonusDays = Math.Max(0, bonusDays.Value);
        }

        if (bonusSessions.HasValue)
        {
            BonusSessions = Math.Max(0, bonusSessions.Value);
            if (TotalSessions.HasValue)
            {
                RemainingCheckins = Math.Max(0, TotalSessions.Value - (UsedSessions ?? 0));
            }
        }

        if (!string.IsNullOrWhiteSpace(terms))
        {
            Terms = terms;
        }

        if (note != null)
        {
            NoteForAdmin = note;
        }
    }

    public void UpdatePendingPricing(
        decimal? discountPercent,
        decimal? discountAmount,
        string? couponCode,
        string? promotionName,
        bool? applyVat,
        decimal? vatPercent)
    {
        if (Status != MemberPackageStatus.PendingSignature && Status != MemberPackageStatus.PendingPayment)
        {
            return;
        }

        if (discountPercent.HasValue)
        {
            DiscountPercent = Math.Clamp(discountPercent.Value, 0m, 100m);
        }

        if (discountAmount.HasValue)
        {
            DiscountAmount = Math.Max(0m, discountAmount.Value);
        }

        if (couponCode != null)
        {
            CouponCode = string.IsNullOrWhiteSpace(couponCode) ? null : couponCode;
        }

        if (promotionName != null)
        {
            PromotionName = string.IsNullOrWhiteSpace(promotionName) ? null : promotionName;
        }

        var effectiveApplyVat = applyVat ?? ApplyVat;
        ApplyVat = effectiveApplyVat;
        if (effectiveApplyVat)
        {
            var effectiveVatPercent = vatPercent ?? (VatPercent > 0 ? VatPercent : 10m);
            VatPercent = effectiveVatPercent;
            VatAmount = Math.Round(Math.Max(0m, PriceAtPurchase) * (effectiveVatPercent / 100m), 0);
        }
        else
        {
            VatPercent = 0m;
            VatAmount = 0m;
        }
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
        if (Status != MemberPackageStatus.Suspended && Status != MemberPackageStatus.Locked)
        {
            Status = MemberPackageStatus.Active;
        }
        ActivatedAt ??= DateTime.UtcNow;
    }

    public void ActivateAt(DateOnly activationDate)
    {
        var durationDays = Math.Max(1, EndDate.DayNumber - StartDate.DayNumber);
        StartDate = activationDate;
        EndDate = activationDate.AddDays(durationDays);
        Activate();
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

    public void SuspendForViolation(DateOnly freezeStartDate, DateOnly suspendedUntil, string reason)
    {
        Status = MemberPackageStatus.Suspended;
        FreezeStartDate = freezeStartDate;
        SuspendedUntil = suspendedUntil;
        SuspendedReason = reason;
        NoteForAdmin = reason;
    }

    public bool IsSuspendedForViolation() =>
        Status == MemberPackageStatus.Suspended &&
        SuspendedReason is not null &&
        SuspendedReason.StartsWith(MemberViolationPolicy.ViolationSuspendReasonPrefix, StringComparison.OrdinalIgnoreCase);

    public void UpdateViolationSuspensionUntil(DateOnly suspendedUntil)
    {
        if (IsSuspendedForViolation())
        {
            SuspendedUntil = suspendedUntil;
        }
    }

    public void LockForViolation(string reason)
    {
        Status = MemberPackageStatus.Locked;
        SuspendedUntil = null;
        SuspendedReason = reason;
        CancelReason = reason;
        CancelledAt ??= DateTime.UtcNow;
        NoteForAdmin = reason;
    }

    public void Reinstate(int extensionDays = 0)
    {
        if (Status != MemberPackageStatus.Suspended && Status != MemberPackageStatus.Locked)
        {
            Status = MemberPackageStatus.Active;
        }
        else if (Status == MemberPackageStatus.Suspended)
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
        if (Status != MemberPackageStatus.Suspended && Status != MemberPackageStatus.Locked)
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

    public int GetRemainingPtSessions()
    {
        if (RemainingCheckins.HasValue)
        {
            return Math.Max(0, RemainingCheckins.Value);
        }

        if (TotalSessions.HasValue)
        {
            return Math.Max(0, TotalSessions.Value - (UsedSessions ?? 0));
        }

        return 0;
    }

    public void CompletePtSession()
    {
        var remaining = GetRemainingPtSessions();
        if (remaining <= 0)
        {
            return;
        }

        RemainingCheckins = remaining - 1;
        UsedSessions = (UsedSessions ?? 0) + 1;
    }

    public decimal CalculateUsedValue(DateOnly asOfDate)
    {
        if (TotalSessions.HasValue && TotalSessions.Value > 0)
        {
            var usedSessions = UsedSessions ?? 0;
            return Math.Round(PriceAtPurchase * usedSessions / TotalSessions.Value, 0, MidpointRounding.AwayFromZero);
        }

        var totalDays = Math.Max(1, EndDate.DayNumber - StartDate.DayNumber);
        var remainingDays = Math.Max(0, EndDate.DayNumber - asOfDate.DayNumber);
        var usedDays = Math.Clamp(totalDays - remainingDays, 0, totalDays);
        return Math.Round(PriceAtPurchase * usedDays / totalDays, 0, MidpointRounding.AwayFromZero);
    }

    public (decimal OldUnitPrice, decimal NewUnitPrice, decimal UpgradeFee) CalculateTrainerUpgradeFee(
        bool isPtPackage,
        decimal? sourceTrainerPricePerSession,
        Guid? targetTrainerId,
        decimal? targetTrainerPricePerSession)
    {
        if (!isPtPackage || !targetTrainerId.HasValue || targetTrainerId == TrainerId)
        {
            return (sourceTrainerPricePerSession ?? 0m, targetTrainerPricePerSession ?? 0m, 0m);
        }

        var fallbackUnitPrice = TotalSessions is > 0 && PriceAtPurchase > 0
            ? Math.Round(PriceAtPurchase / TotalSessions.Value, 0, MidpointRounding.AwayFromZero)
            : 0m;

        var oldUnitPrice = sourceTrainerPricePerSession is > 0
            ? sourceTrainerPricePerSession.Value
            : fallbackUnitPrice;

        var newUnitPrice = targetTrainerPricePerSession is > 0
            ? targetTrainerPricePerSession.Value
            : oldUnitPrice;

        var sessions = RemainingCheckins ?? TotalSessions ?? 0;
        var upgradeFee = newUnitPrice > oldUnitPrice && sessions > 0
            ? (newUnitPrice - oldUnitPrice) * sessions
            : 0m;

        return (oldUnitPrice, newUnitPrice, upgradeFee);
    }
}
