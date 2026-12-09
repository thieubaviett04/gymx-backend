namespace GymX.Application.Modules.MemberViolations.DTOs.Request;

public sealed record CreateMemberViolationRequest(
    Guid MemberId,
    Guid PenaltyRuleId,
    DateTime OccurredAt,
    string? EvidenceUrl = null,
    string? Note = null,
    int? SuspensionDays = null,
    Guid? RecordedBy = null);

public sealed record ReviewMemberViolationRequest(
    bool Approve,
    string? AppliedPolicy = null,
    int? SuspensionDays = null,
    string? ReviewNote = null);
