using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Employees;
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
    public decimal FinalTotalAmount => PriceAtPurchase + VatAmount;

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

    public static MemberPackage Register(
        Guid memberId,
        Package package,
        Trainer? trainer,
        Guid? trainerId,
        DateOnly startDate,
        decimal? customPrice,
        decimal discountPercent,
        decimal discountAmount,
        int bonusMonths,
        int bonusDays,
        int bonusSessions,
        bool applyVat,
        decimal vatPercent,
        string contractNumber,
        DateOnly contractDate,
        Guid? creatorId,
        Guid? salesEmployeeId,
        DateOnly? customerSignedDate,
        bool requireElectronicSignature,
        string? couponCode,
        string? promotionName,
        string? terms,
        string? noteForAdmin)
    {
        var termsCalc = CalculateCommercialTerms(
            package, trainer, startDate, customPrice,
            discountPercent, discountAmount, bonusMonths, bonusDays, bonusSessions,
            applyVat, vatPercent);

        var entity = Create(
            memberId, package.Id, termsCalc.EffectivePrice, startDate, termsCalc.EndDate,
            termsCalc.TotalSessions, creatorId, totalSessions: termsCalc.TotalSessions, trainerId: trainer?.Id ?? trainerId);
        entity.SetContractMetadata(
            contractNumber, contractDate, termsCalc.DiscountPercent, termsCalc.DiscountAmount,
            termsCalc.BonusMonths, termsCalc.BonusDays, salesEmployeeId,
            requireElectronicSignature ? null : customerSignedDate, terms, noteForAdmin);
        entity.SetPricingExtras(
            couponCode, promotionName, termsCalc.BonusSessions,
            applyVat, termsCalc.VatPercent, termsCalc.VatAmount);
        return entity;
    }

    public void RevisePendingCommercialTerms(
        Package targetPackage,
        Trainer? targetTrainer,
        Guid? targetTrainerId,
        DateOnly? requestedStartDate,
        decimal? requestedDiscountPercent,
        decimal? requestedDiscountAmount,
        int? requestedBonusMonths,
        int? requestedBonusDays,
        int? requestedBonusSessions,
        bool? requestedApplyVat,
        decimal? requestedVatPercent,
        Guid? salesEmployeeId,
        DateOnly? contractDate,
        DateOnly? customerSignedDate,
        bool hasUnsignedElectronicContract,
        string? couponCode,
        string? promotionName,
        string? terms,
        string? note)
    {
        if (Status != MemberPackageStatus.PendingSignature && Status != MemberPackageStatus.PendingPayment)
            return;

        var isPtTarget = targetPackage.TotalSessions is > 0;
        var effectiveStartDate = requestedStartDate ?? StartDate;
        var effectiveBonusMonths = isPtTarget ? 0 : Math.Max(0, requestedBonusMonths ?? BonusMonths);
        var effectiveBonusDays = isPtTarget ? 0 : Math.Max(0, requestedBonusDays ?? BonusDays);
        var effectiveBonusSessions = isPtTarget ? Math.Max(0, requestedBonusSessions ?? BonusSessions) : 0;
        var effectiveApplyVat = requestedApplyVat ?? ApplyVat;
        var effectiveVatPercent = requestedVatPercent ?? (VatPercent > 0m ? VatPercent : 10m);

        var termsCalc = CalculateCommercialTerms(
            targetPackage, targetTrainer, effectiveStartDate, customPrice: null,
            requestedDiscountPercent ?? DiscountPercent, requestedDiscountAmount ?? DiscountAmount,
            effectiveBonusMonths, effectiveBonusDays, effectiveBonusSessions,
            effectiveApplyVat, effectiveVatPercent);

        UpdatePendingCommercialPackage(
            targetPackage.Id, targetTrainerId, termsCalc.EffectivePrice,
            effectiveStartDate, termsCalc.EndDate, termsCalc.TotalSessions);
        UpdateAdministrativeDetails(
            salesEmployeeId, salesEmployeeId.HasValue, contractDate,
            hasUnsignedElectronicContract ? null : customerSignedDate,
            termsCalc.BonusMonths, termsCalc.BonusDays, termsCalc.BonusSessions, terms, note);
        UpdatePendingPricing(
            termsCalc.DiscountPercent, termsCalc.DiscountAmount, couponCode, promotionName,
            effectiveApplyVat, termsCalc.VatPercent);
        SetPricingExtras(
            couponCode ?? CouponCode, promotionName ?? PromotionName, termsCalc.BonusSessions,
            effectiveApplyVat, termsCalc.VatPercent, termsCalc.VatAmount);
    }

    private static (
        DateOnly EndDate,
        decimal EffectivePrice,
        decimal DiscountPercent,
        decimal DiscountAmount,
        int BonusMonths,
        int BonusDays,
        int BonusSessions,
        int? TotalSessions,
        decimal VatPercent,
        decimal VatAmount) CalculateCommercialTerms(
            Package package,
            Trainer? trainer,
            DateOnly startDate,
            decimal? customPrice,
            decimal discountPercent,
            decimal discountAmount,
            int bonusMonths,
            int bonusDays,
            int bonusSessions,
            bool applyVat,
            decimal vatPercent)
    {
        var safeBonusMonths = Math.Max(0, bonusMonths);
        var safeBonusDays = Math.Max(0, bonusDays);
        var safeBonusSessions = Math.Max(0, bonusSessions);
        var durationDays = package.DurationDays > 0
            ? package.DurationDays
            : (package.DurationMonths > 0 ? package.DurationMonths * 30 : 30);
        var endDate = startDate.AddMonths(safeBonusMonths).AddDays(durationDays + safeBonusDays);

        var basePrice = package.TotalSessions is > 0 && trainer is not null && trainer.PricePerSession > 0
            ? package.TotalSessions.Value * trainer.PricePerSession
            : (customPrice ?? package.Price);
        var clampedDiscountPercent = Math.Clamp(discountPercent, 0m, 100m);
        var clampedDiscountAmount = Math.Max(0m, discountAmount);
        var effectivePrice = Math.Max(0m, basePrice - Math.Round(basePrice * (clampedDiscountPercent / 100m), 0) - clampedDiscountAmount);

        var effectiveVatPercent = applyVat ? (vatPercent > 0m ? vatPercent : 10m) : 0m;
        var vatPricing = VatPricing.Calculate(effectivePrice, applyVat, effectiveVatPercent, priceIncludesVat: false);
        var combinedSessions = (package.TotalSessions is > 0 ? package.TotalSessions.Value : 0) + safeBonusSessions;
        int? totalSessions = combinedSessions > 0 ? combinedSessions : null;

        return (
            endDate, effectivePrice, clampedDiscountPercent, clampedDiscountAmount,
            safeBonusMonths, safeBonusDays, safeBonusSessions, totalSessions,
            effectiveVatPercent, vatPricing.VatAmount);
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

    public int GetRemainingDays(DateOnly asOfDate) =>
        Math.Max(0, EndDate.DayNumber - asOfDate.DayNumber);

    public int CalculateEarlyReinstateExtensionDays(DateOnly effectiveDate) =>
        SuspendedUntil.HasValue && SuspendedUntil.Value > effectiveDate
            ? SuspendedUntil.Value.DayNumber - effectiveDate.DayNumber
            : 0;

    public decimal CalculatePerSessionPrice(decimal fallbackPrice = 0m) =>
        TotalSessions is > 0 && PriceAtPurchase > 0
            ? Math.Round(PriceAtPurchase / TotalSessions.Value, 0, MidpointRounding.AwayFromZero)
            : fallbackPrice;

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

        var fallbackUnitPrice = CalculatePerSessionPrice();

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
