using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.PayrollBonuses.Commands.DeletePayrollBonus;

public sealed class DeletePayrollBonusCommandHandler(
    IPayrollBonusRepository bonusRepository,
    INotificationService notificationService) : IRequestHandler<DeletePayrollBonusCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        DeletePayrollBonusCommand request,
        CancellationToken cancellationToken)
    {
        var result = await bonusRepository.DeleteBonusAsync(request.Id, cancellationToken);
        if (result.IsSuccess)
        {
            await notificationService.NotifyActivityAsync(
                "Xóa khoản thưởng",
                "đã xóa một khoản thưởng nhân viên.",
                NotificationType.Payroll,
                cancellationToken: cancellationToken);
        }

        return result;
    }
}

