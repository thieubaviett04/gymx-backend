using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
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
            request.Reason,
            cancellationToken);

        if (result.IsSuccess && result.Value > 0)
        {
            var reasonSuffix = string.IsNullOrWhiteSpace(request.Reason) ? string.Empty : $" - {request.Reason.Trim()}";
            await notificationService.NotifyActivityAsync(
                $"Thưởng tháng {request.Month}/{request.Year}",
                $"đã tạo {result.Value} khoản thưởng ({NotificationFormatter.Currency(request.Amount)}){reasonSuffix}.",
                NotificationType.Payroll,
                cancellationToken: cancellationToken);
        }

        return result;
    }
}

