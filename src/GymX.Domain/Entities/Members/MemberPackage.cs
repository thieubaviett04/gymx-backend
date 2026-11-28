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

    public void Activate()
    {
        Status = MemberPackageStatus.Active;
    }

    public void Expire()
    {
        Status = MemberPackageStatus.Expired;
    }

    public void Cancel()
    {
        Status = MemberPackageStatus.Cancelled;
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
        Status = MemberPackageStatus.Active;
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

    public void RecordRenewalMetadata(string? ticketCode, string? note)
    {
        if (!string.IsNullOrWhiteSpace(ticketCode)) LastTicketCode = ticketCode;
        if (!string.IsNullOrWhiteSpace(note)) NoteForAdmin = note;
    }

    public void Renew(DateOnly newEndDate, int? additionalSessions, decimal priceAtRenewal)
    {
        EndDate = newEndDate;
        PriceAtPurchase += priceAtRenewal;
        if (additionalSessions.HasValue)
        {
            RemainingCheckins = (RemainingCheckins ?? 0) + additionalSessions.Value;
            TotalSessions = (TotalSessions ?? 0) + additionalSessions.Value;
        }
        Status = MemberPackageStatus.Active;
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
