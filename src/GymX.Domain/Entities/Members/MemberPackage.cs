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

    public DateOnly? SuspendedUntil { get; private set; }
    public string? SuspendedReason { get; private set; }
    public Guid? TransferredToMemberId { get; private set; }
    public DateTime? TransferredAt { get; private set; }
    public string? NoteForAdmin { get; private set; }

    protected MemberPackage() { }

    public static MemberPackage Create(Guid memberId, Guid packageId, decimal priceAtPurchase, DateOnly startDate, DateOnly endDate, int? remainingCheckins, Guid? registeredBy, int? totalSessions = null)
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
            UsedSessions = 0,
            RegisteredBy = registeredBy,
            Status = MemberPackageStatus.PendingPayment
        };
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

    public void Suspend(DateOnly suspendedUntil, string? reason)
    {
        Status = MemberPackageStatus.Suspended;
        SuspendedUntil = suspendedUntil;
        SuspendedReason = reason;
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

    public void TransferTo(Guid targetMemberId)
    {
        Status = MemberPackageStatus.TransferredOut;
        TransferredToMemberId = targetMemberId;
        TransferredAt = DateTime.UtcNow;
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
