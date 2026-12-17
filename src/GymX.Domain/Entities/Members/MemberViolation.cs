using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Payroll;

namespace GymX.Domain.Entities.Members;

public class MemberViolation : EntityAuditBase
{
    public string ViolationCode { get; private set; } = string.Empty;
    public Guid MemberId { get; private set; }
    public Guid PenaltyRuleId { get; private set; }
    public decimal FineAmount { get; private set; }
    public DateTime OccurredAt { get; private set; }
    public string? EvidenceUrl { get; private set; }
    public string? Note { get; private set; }
    public string Status { get; private set; } = MemberViolationStatus.Pending;
    public Guid RecordedBy { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public string? AppliedPolicy { get; private set; }
    public int? SuspensionDays { get; private set; }
    public string? ReviewNote { get; private set; }

    public virtual Member Member { get; private set; } = null!;
    public virtual PenaltyRule PenaltyRule { get; private set; } = null!;

    protected MemberViolation() { }

    public static MemberViolation CreatePending(
        string violationCode,
        Guid memberId,
        Guid penaltyRuleId,
        decimal fineAmount,
        DateTime occurredAt,
        Guid recordedBy,
        string? evidenceUrl = null,
        string? note = null)
    {
        var normalizedOccurredAt = occurredAt.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(occurredAt, DateTimeKind.Utc)
            : occurredAt.ToUniversalTime();

        return new MemberViolation
        {
            ViolationCode = violationCode.Trim().ToUpperInvariant(),
            MemberId = memberId,
            PenaltyRuleId = penaltyRuleId,
            FineAmount = fineAmount,
            OccurredAt = normalizedOccurredAt,
            RecordedBy = recordedBy,
            EvidenceUrl = string.IsNullOrWhiteSpace(evidenceUrl) ? null : evidenceUrl.Trim(),
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            Status = MemberViolationStatus.Pending
        };
    }

    public static int? NormalizeSuspensionDays(string appliedPolicy, int? requestedSuspensionDays) =>
        string.Equals(appliedPolicy, MemberViolationPolicy.Suspend, StringComparison.OrdinalIgnoreCase)
            ? Math.Clamp(requestedSuspensionDays ?? 7, 1, 365)
            : null;

    public void Approve(
        Guid reviewedBy,
        string appliedPolicy,
        int? suspensionDays = null,
        string? reviewNote = null)
    {
        Status = MemberViolationStatus.Approved;
        ReviewedBy = reviewedBy == Guid.Empty ? null : reviewedBy;
        ReviewedAt = DateTime.UtcNow;
        AppliedPolicy = appliedPolicy.Trim().ToUpperInvariant();
        SuspensionDays = AppliedPolicy == MemberViolationPolicy.Suspend ? suspensionDays : null;
        ReviewNote = string.IsNullOrWhiteSpace(reviewNote) ? null : reviewNote.Trim();
    }

    public void Reject(Guid reviewedBy, string? reviewNote = null)
    {
        Status = MemberViolationStatus.Rejected;
        ReviewedBy = reviewedBy == Guid.Empty ? null : reviewedBy;
        ReviewedAt = DateTime.UtcNow;
        AppliedPolicy = null;
        SuspensionDays = null;
        ReviewNote = string.IsNullOrWhiteSpace(reviewNote) ? null : reviewNote.Trim();
    }

    public void RescheduleSuspensionDays(int suspensionDays)
    {
        if (Status == MemberViolationStatus.Approved && AppliedPolicy == MemberViolationPolicy.Suspend)
        {
            SuspensionDays = Math.Max(0, suspensionDays);
        }
    }
}
