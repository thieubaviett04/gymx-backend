using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.PenaltyRules.Commands.DiscontinuePenaltyRule;

public class DiscontinuePenaltyRuleCommandHandler(
    IPenaltyRuleRepository penaltyRuleRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DiscontinuePenaltyRuleCommand, Result>
{
    public async Task<Result> Handle(DiscontinuePenaltyRuleCommand command, CancellationToken cancellationToken)
    {
        var penaltyRule = await penaltyRuleRepository.GetByIdAsync(command.RuleId, cancellationToken);
        if (penaltyRule is null || penaltyRule.IsDeleted)
        {
            return Result.Failure(Error.NotFound("PenaltyRule.NotFound", "Không tìm thấy thông tin quy định phạt."));
        }

        penaltyRule.Discontinue();
        penaltyRuleRepository.Update(penaltyRule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Ngừng áp dụng quy định phạt",
            $"Đã ngừng áp dụng quy định phạt '{penaltyRule.Name}'.",
            GymX.Domain.Constants.NotificationType.Payroll,
            cancellationToken: cancellationToken);

        return Result.Success();
    }
}
