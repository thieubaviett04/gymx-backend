using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.PayrollBonuses.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Payroll;
using MediatR;

namespace GymX.Application.Modules.PayrollBonuses.Commands.UpdatePayrollBonus;

public sealed class UpdatePayrollBonusCommandHandler(
    IPayrollBonusRepository bonusRepository,
    INotificationService notificationService) : IRequestHandler<UpdatePayrollBonusCommand, Result<PayrollBonusDto>>
{
    public async Task<Result<PayrollBonusDto>> Handle(
        UpdatePayrollBonusCommand request,
        CancellationToken cancellationToken)
    {
        var result = await bonusRepository.UpdateBonusAsync(
            request.Id,
            request.Amount,
            request.BonusType,
            cancellationToken);

        if (result.IsSuccess)
        {
            var reason = PayrollBonusTypes.GetDefaultReason(request.BonusType);
            await notificationService.NotifyActivityAsync(
                "Cập nhật khoản thưởng",
                $"đã cập nhật khoản thưởng ({NotificationFormatter.Currency(request.Amount)}) - {reason}.",
                NotificationType.Payroll,
                cancellationToken: cancellationToken);
        }

        return result;
    }
}

