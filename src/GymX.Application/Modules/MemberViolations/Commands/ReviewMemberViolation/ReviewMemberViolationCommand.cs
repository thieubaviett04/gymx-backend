using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.MemberViolations.Commands.ReviewMemberViolation;

public sealed record ReviewMemberViolationCommand(
    Guid Id,
    bool Approve,
    Guid ReviewedBy,
    string? AppliedPolicy = null,
    int? SuspensionDays = null,
    string? ReviewNote = null) : IRequest<Result<MemberViolationDetailDto>>;
