using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.MemberViolations.Commands.CreateMemberViolation;

public sealed record CreateMemberViolationCommand(
    Guid MemberId,
    Guid PenaltyRuleId,
    DateTime OccurredAt,
    Guid RecordedBy,
    string? EvidenceUrl = null,
    string? Note = null,
    bool AutoApprove = false,
    int? SuspensionDays = null,
    Guid? ReviewedBy = null) : IRequest<Result<MemberViolationDetailDto>>;
