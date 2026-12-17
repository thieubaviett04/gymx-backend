using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Payroll;
using MediatR;

namespace GymX.Application.Modules.PayrollBonuses.Commands.CreatePayrollBonus;

public sealed class CreatePayrollBonusCommandHandler(
    IPayrollBonusRepository bonusRepository,
    INotificationService notificationService) : IRequestHandler<CreatePayrollBonusCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
        CreatePayrollBonusCommand request,
        CancellationToken cancellationToken)
    {
        var result = await bonusRepository.CreateBonusesAsync(
            request.Month,
            request.Year,
            request.BonusType,
            request.TargetType,
            request.Position,
            request.EmployeeIds,
            request.Amount,
            cancellationToken);

        if (result.IsSuccess && result.Value > 0)
        {
            var reason = PayrollBonusTypes.GetDefaultReason(request.BonusType);
            await notificationService.NotifyActivityAsync(
                $"Thưởng tháng {request.Month}/{request.Year}",
                $"đã tạo {result.Value} khoản thưởng ({NotificationFormatter.Currency(request.Amount)}) - {reason}.",
                NotificationType.Payroll,
                cancellationToken: cancellationToken);
        }

        return result;
    }
}

