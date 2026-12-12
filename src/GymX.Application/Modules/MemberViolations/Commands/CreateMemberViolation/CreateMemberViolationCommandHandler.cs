using GymX.Application.Common.Exceptions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.MemberViolations.Commands.CreateMemberViolation;

public class CreateMemberViolationCommandHandler(
    IMemberViolationRepository memberViolationRepository,
    IMemberRepository memberRepository,
    IPenaltyRuleRepository penaltyRuleRepository,
    IMemberViolationEnforcementService violationEnforcementService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IEmployeeRepository? employeeRepository = null) : IRequestHandler<CreateMemberViolationCommand, Result<MemberViolationDetailDto>>
{
    private const int MaxRetryCount = 3;

    public async Task<Result<MemberViolationDetailDto>> Handle(
        CreateMemberViolationCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.MemberNotFound);
        }

        var penaltyRule = await penaltyRuleRepository.GetByIdAsync(command.PenaltyRuleId, cancellationToken);
        if (penaltyRule is null || penaltyRule.IsDeleted)
        {
            return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.PenaltyRuleNotFound);
        }

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var isRuleActive = penaltyRule.Status == PenaltyRuleStatus.Active ||
                           penaltyRule.Status == PenaltyRuleStatus.Applied ||
                           (penaltyRule.Status == PenaltyRuleStatus.Pending && penaltyRule.EffectiveDate <= todayVn);

        if (!isRuleActive)
        {
            return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.PenaltyRuleNotActive);
        }

        var isForMember = string.Equals(penaltyRule.ViolationType, RuleTargetAudience.Member, StringComparison.OrdinalIgnoreCase);
        if (!isForMember)
        {
            return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.TargetAudienceMismatch);
        }

        var occurredAtVn = command.OccurredAt.Kind == DateTimeKind.Utc
            ? command.OccurredAt.AddHours(7)
            : command.OccurredAt;
        var occurredDate = DateOnly.FromDateTime(occurredAtVn);
        if (occurredDate < penaltyRule.EffectiveDate)
        {
            return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.OccurredBeforeRuleEffectiveDate);
        }

        var effectiveRecordedBy = command.RecordedBy;
        if (employeeRepository is not null)
        {
            var performer = await employeeRepository.ResolvePerformerAsync(command.RecordedBy, cancellationToken);
            if (performer is null)
            {
                return Result.Failure<MemberViolationDetailDto>(EmployeeErrors.PerformerNotFound);
            }
            effectiveRecordedBy = performer.Value.UserId;
        }

        for (var attempt = 1; attempt <= MaxRetryCount; attempt++)
        {
            var code = await memberViolationRepository.GenerateNextCodeAsync(command.OccurredAt, cancellationToken);
            var entity = MemberViolation.CreatePending(
                code,
                command.MemberId,
                command.PenaltyRuleId,
                penaltyRule.FineAmount,
                command.OccurredAt,
                effectiveRecordedBy,
                command.EvidenceUrl,
                command.Note);

            string? appliedPolicy = null;
            int? appliedSuspensionDays = null;

            if (command.AutoApprove)
            {
                appliedPolicy = member.ResolveNextSuggestedPolicy();
                appliedSuspensionDays = appliedPolicy == MemberViolationPolicy.Suspend
                    ? Math.Clamp(command.SuspensionDays ?? 7, 1, 365)
                    : null;

                entity.Approve(command.ReviewedBy ?? effectiveRecordedBy, appliedPolicy, appliedSuspensionDays, null);
                member.RecordApprovedViolation(appliedPolicy);
                memberRepository.Update(member);

                if (appliedPolicy == MemberViolationPolicy.Suspend && appliedSuspensionDays.HasValue)
                {
                    await violationEnforcementService.SuspendActiveContractsAsync(
                        member,
                        entity.ViolationCode,
                        appliedSuspensionDays.Value,
                        cancellationToken);
                }
                else if (appliedPolicy == MemberViolationPolicy.Ban)
                {
                    await violationEnforcementService.LockMemberAccountAndContractsAsync(
                        member,
                        entity.ViolationCode,
                        cancellationToken);
                }
            }

            await memberViolationRepository.AddAsync(entity, cancellationToken);

            try
            {
                await unitOfWork.SaveChangesAsync(cancellationToken);
                var detail = await memberViolationRepository.GetDetailByIdAsync(entity.Id, cancellationToken);

                var offenseNumber = command.AutoApprove ? member.ViolationCount : member.ViolationCount + 1;
                var memberDisplay = detail is not null
                    ? $"{detail.MemberName} ({member.MemberCode})"
                    : member.MemberCode;

                if (command.AutoApprove)
                {
                    var autoPolicyDesc = appliedPolicy switch
                    {
                        MemberViolationPolicy.Suspend => $"tạm ngưng sử dụng dịch vụ {appliedSuspensionDays ?? 7} ngày",
                        MemberViolationPolicy.Ban => "khóa tài khoản hội viên và toàn bộ hợp đồng gói tập",
                        _ => "nhắc nhở vi phạm"
                    };

                    await notificationService.NotifyActivityAsync(
                        "Ghi nhận và áp dụng vi phạm hội viên",
                        $"đã ghi nhận biên bản {entity.ViolationCode} cho hội viên {memberDisplay} về lỗi '{penaltyRule.Name}' và áp dụng {autoPolicyDesc}.",
                        NotificationType.Payroll,
                        additionalRecipientUserIds: [member.UserId],
                        cancellationToken: cancellationToken);

                    return Result.Success(detail!);
                }

                var (notifyTitle, notifyDesc) = offenseNumber switch
                {
                    <= MemberViolationPolicy.DefaultWarningThreshold => (
                        $"Ghi nhận vi phạm hội viên (Lần {offenseNumber})",
                        $"vừa lập biên bản vi phạm {entity.ViolationCode} cho hội viên {memberDisplay} - Vi phạm lần {offenseNumber} về lỗi '{penaltyRule.Name}' (mặc định nhắc nhở)."
                    ),
                    var n when n == MemberViolationPolicy.DefaultWarningThreshold + 1 => (
                        $"Cảnh báo hội viên vi phạm lần {n} chờ chế tài",
                        $"vừa lập biên bản vi phạm {entity.ViolationCode} cho hội viên {memberDisplay} - Hội viên đã vi phạm lần {n} (vượt ngưỡng nhắc nhở) về lỗi '{penaltyRule.Name}', đề nghị Admin xem xét ngưng sử dụng dịch vụ."
                    ),
                    _ => (
                        $"Cảnh báo khẩn: Hội viên vi phạm lần {offenseNumber}",
                        $"vừa lập biên bản vi phạm {entity.ViolationCode} cho hội viên {memberDisplay} - Hội viên đã vi phạm lần thứ {offenseNumber} về lỗi '{penaltyRule.Name}', đề nghị Admin xem xét chế tài khóa tài khoản và toàn bộ hợp đồng gói tập."
                    ),
                };

                await notificationService.NotifyActivityAsync(
                    notifyTitle,
                    notifyDesc,
                    NotificationType.Payroll,
                    cancellationToken: cancellationToken);

                return Result.Success(detail!);
            }
            catch (UniqueConstraintException) when (attempt < MaxRetryCount)
            {
            }
        }

        return Result.Failure<MemberViolationDetailDto>(MemberViolationErrors.CodeGenerationFailed);
    }
}
