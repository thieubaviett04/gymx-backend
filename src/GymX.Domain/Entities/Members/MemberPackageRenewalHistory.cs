using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Packages;

namespace GymX.Domain.Entities.Members;

public class MemberPackageRenewalHistory : EntityAuditBase
{
    public string TicketCode { get; private set; } = string.Empty;
    public Guid MemberPackageId { get; private set; }
    public Guid MemberId { get; private set; }
    public int RenewalNumber { get; private set; }
    public string RenewalType { get; private set; } = RenewalTypeConstants.FromOldExpiry;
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
    public bool ActivateImmediately { get; private set; } = true;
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
        string? createdByName = null,
        bool activateImmediately = true)
    {
        return new MemberPackageRenewalHistory
        {
            TicketCode = ticketCode,
            MemberPackageId = memberPackageId,
            MemberId = memberId,
            RenewalNumber = renewalNumber,
            RenewalType = string.IsNullOrWhiteSpace(renewalType) ? RenewalTypeConstants.FromOldExpiry : renewalType,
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
            ActivateImmediately = activateImmediately,
            PreviousPackageStatus = previousPackageStatus,
            Status = status,
            CreatedByName = createdByName
        };
    }

    public static MemberPackageRenewalHistory CreateForSignature(
        string ticketCode,
        MemberPackage memberPackage,
        Package? package,
        int renewalNumber,
        DateOnly extensionDate,
        DateOnly todayVietnam,
        string? requestedRenewalType,
        int? requestedExtensionMonths,
        int? requestedExtensionDays,
        DateOnly? overrideNewEndDate,
        int? additionalSessions,
        decimal price,
        decimal discountPercent,
        decimal discountAmount,
        bool applyVat,
        decimal vatPercent,
        bool priceIncludesVat,
        string? paymentMethod,
        Guid? salesEmployeeId,
        string? note,
        string? createdByName,
        bool activateImmediately,
        decimal? trainerPricePerSession = null)
    {
        var isPtPackage = package?.TotalSessions is > 0;
        int extensionMonths;
        int extensionDays;
        int effectiveSessions;
        decimal effectivePrice;
        DateOnly? effectiveOverrideEndDate;

        if (isPtPackage)
        {
            effectiveSessions = additionalSessions is > 0
                ? additionalSessions.Value
                : package!.TotalSessions!.Value;
            (extensionMonths, extensionDays) = ResolvePtExtensionDuration(package!, effectiveSessions);
            effectiveOverrideEndDate = null;
            effectivePrice = trainerPricePerSession is > 0m
                ? effectiveSessions * trainerPricePerSession.Value
                : (price > 0m ? price : ResolvePtRenewalBasePrice(package!, memberPackage, null, effectiveSessions));
        }
        else
        {
            var defaultDurationDays = package?.DurationDays > 0
                ? package.DurationDays
                : (package?.DurationMonths > 0 ? package.DurationMonths * 30 : 30);
            extensionMonths = Math.Max(0, requestedExtensionMonths ?? 0);
            extensionDays = requestedExtensionDays.HasValue
                ? Math.Max(0, requestedExtensionDays.Value)
                : (extensionMonths > 0 ? 0 : defaultDurationDays);
            effectiveSessions = Math.Max(0, additionalSessions ?? 0);
            effectiveOverrideEndDate = overrideNewEndDate;
            effectivePrice = price;
        }

        var (renewalType, newStartDate, newEndDate) = CalculateRenewalDates(
            memberPackage.StartDate, memberPackage.EndDate, todayVietnam,
            requestedRenewalType, extensionMonths, extensionDays, effectiveOverrideEndDate);
        var pricing = CalculatePricing(effectivePrice, discountPercent, discountAmount, applyVat, vatPercent, priceIncludesVat);

        return Create(
            ticketCode, memberPackage.Id, memberPackage.MemberId, renewalNumber, renewalType, extensionDate,
            memberPackage.StartDate, newStartDate, memberPackage.EndDate, newEndDate,
            extensionMonths, extensionDays, effectiveSessions,
            effectivePrice, discountPercent, discountAmount,
            applyVat, vatPercent, pricing.VatAmount, priceIncludesVat,
            pricing.TotalWithVat, 0m, paymentMethod ?? PaymentMethodType.Cash,
            null, salesEmployeeId, null, note, memberPackage.Status,
            RenewalTicketStatus.PendingSignature, createdByName, activateImmediately);
    }

    public static (int AddedMonths, int AddedDays) ResolvePtExtensionDuration(Package package, int additionalSessions)
    {
        var baseSessions = Math.Max(1, package.TotalSessions ?? 1);
        var sessions = Math.Max(1, additionalSessions);

        if (package.DurationMonths > 0 && (sessions * package.DurationMonths) % baseSessions == 0)
            return ((sessions * package.DurationMonths) / baseSessions, 0);

        var baseDays = package.DurationDays > 0
            ? package.DurationDays
            : (package.DurationMonths > 0 ? package.DurationMonths * 30 : 30);
        var calculatedDays = (int)Math.Ceiling((decimal)sessions * baseDays / baseSessions);
        return (0, Math.Max(1, calculatedDays));
    }

    public static decimal ResolvePtRenewalBasePrice(
        Package package,
        MemberPackage memberPackage,
        decimal? trainerPricePerSession,
        int additionalSessions)
    {
        var sessions = Math.Max(0, additionalSessions);
        if (sessions <= 0)
            return 0m;

        if (trainerPricePerSession is > 0m)
            return sessions * trainerPricePerSession.Value;

        if (package.Price > 0m && package.TotalSessions is > 0)
            return Math.Round(package.Price / package.TotalSessions.Value * sessions, 0);

        if (memberPackage.PriceAtPurchase > 0m && memberPackage.TotalSessions is > 0)
            return Math.Round(memberPackage.PriceAtPurchase / memberPackage.TotalSessions.Value * sessions, 0);

        return package.Price;
    }

    public static (string NormalizedRenewalType, DateOnly NewStartDate, DateOnly NewEndDate) CalculateRenewalDates(
        DateOnly currentStartDate,
        DateOnly currentEndDate,
        DateOnly todayVietnam,
        string? renewalType,
        int extensionMonths,
        int extensionDays,
        DateOnly? overrideNewEndDate)
    {
        var isFromToday = string.Equals(renewalType, RenewalTypeConstants.FromToday, StringComparison.OrdinalIgnoreCase);
        var baseDate = isFromToday
            ? todayVietnam
            : (currentEndDate > todayVietnam ? currentEndDate : todayVietnam);
        var newStartDate = isFromToday ? todayVietnam : currentStartDate;
        var newEndDate = overrideNewEndDate ?? baseDate.AddMonths(extensionMonths).AddDays(extensionDays);
        return (isFromToday ? RenewalTypeConstants.FromToday : RenewalTypeConstants.FromOldExpiry, newStartDate, newEndDate);
    }

    public static VatPricing CalculatePricing(
        decimal basePrice,
        decimal discountPercent,
        decimal discountAmount,
        bool applyVat,
        decimal vatPercent,
        bool priceIncludesVat)
    {
        var discountByPercent = Math.Round(basePrice * (Math.Clamp(discountPercent, 0m, 100m) / 100m), 0);
        var baseAfterDiscount = Math.Max(0m, basePrice - discountByPercent - Math.Max(0m, discountAmount));
        return VatPricing.Calculate(baseAfterDiscount, applyVat, vatPercent, priceIncludesVat);
    }

    public decimal GetPreVatAmount() => Math.Max(0m, TotalAmount - VatAmount);

    public string BuildInvoiceDescription() => $"Gia hạn hợp đồng - Phiếu {TicketCode}";

    public void AttachInvoice(Guid invoiceId)
    {
        InvoiceId = invoiceId;
    }

    public void MarkSignedAwaitingPayment()
    {
        if (Status == RenewalTicketStatus.PendingSignature)
        {
            Status = RenewalTicketStatus.PendingPayment;
        }
    }

    public void MarkActive(decimal paidAmount)
    {
        PaidAmount = paidAmount;
        Status = RenewalTicketStatus.Active;
    }

    public void MarkScheduled(decimal paidAmount)
    {
        PaidAmount = paidAmount;
        Status = RenewalTicketStatus.Scheduled;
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
