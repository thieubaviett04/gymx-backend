using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.MemberViolations.Commands.ReviewMemberViolation;

public class ReviewMemberViolationCommandHandler(
    IMemberViolationRepository memberViolationRepository,
    IMemberRepository memberRepository,
    IMemberViolationEnforcementService violationEnforcementService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<ReviewMemberViolationCommand, Result<MemberViolationDetailDto>>
{
    public async Task<Result<MemberViolationDetailDto>> Handle(
        ReviewMemberViolationCommand command,
        CancellationToken cancellationToken)
    {
        var violation = await memberViolationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (violation is null)
        {
            return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.NotFound);
        }

        if (violation.Status != MemberViolationStatus.Pending)
        {
            return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.AlreadyReviewed);
        }

        var member = await memberRepository.GetByIdAsync(violation.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.MemberNotFound);
        }

        string? policySummary = null;

        if (command.Approve)
        {
            var policy = command.AppliedPolicy!.Trim().ToUpperInvariant();
            var suspensionDays = policy == MemberViolationPolicy.Suspend
                ? Math.Clamp(command.SuspensionDays ?? 7, 1, 365)
                : (int?)null;

            violation.Approve(command.ReviewedBy, policy, suspensionDays, command.ReviewNote);
            member.RecordApprovedViolation(policy);
            memberRepository.Update(member);

            if (policy == MemberViolationPolicy.Suspend && suspensionDays.HasValue)
            {
                var suspendedContractsCount = await violationEnforcementService.SuspendActiveContractsAsync(
                    member,
                    violation.ViolationCode,
                    suspensionDays.Value,
                    cancellationToken);

                policySummary = $"tạm ngưng sử dụng dịch vụ {suspensionDays.Value} ngày (tạm ngưng {suspendedContractsCount} hợp đồng đang hiệu lực)";
            }
            else if (policy == MemberViolationPolicy.Ban)
            {
                var lockedContractsCount = await violationEnforcementService.LockMemberAccountAndContractsAsync(
                    member,
                    violation.ViolationCode,
                    cancellationToken);

                policySummary = $"khóa tài khoản hội viên và khóa toàn bộ {lockedContractsCount} hợp đồng gói tập";
            }
            else
            {
                policySummary = "nhắc nhở vi phạm (giữ nguyên quyền sử dụng dịch vụ)";
            }
        }
        else
        {
            violation.Reject(command.ReviewedBy, command.ReviewNote);
        }

        memberViolationRepository.Update(violation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberViolationRepository.GetDetailByIdAsync(violation.Id, cancellationToken);

        var notificationDesc = command.Approve
            ? $"đã duyệt biên bản vi phạm {violation.ViolationCode} của hội viên {member.MemberCode}: áp dụng {policySummary}."
            : $"đã từ chối biên bản vi phạm {violation.ViolationCode} của hội viên {member.MemberCode}.";

        await notificationService.NotifyActivityAsync(
            command.Approve ? "Đã duyệt vi phạm hội viên" : "Từ chối biên bản vi phạm hội viên",
            notificationDesc,
            NotificationType.Payroll,
            additionalRecipientUserIds: [violation.RecordedBy, member.UserId],
            cancellationToken: cancellationToken);

        return Result.Success(detail!);
    }
}
