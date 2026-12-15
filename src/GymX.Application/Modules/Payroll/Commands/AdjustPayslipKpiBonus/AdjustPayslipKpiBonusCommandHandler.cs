using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Payroll.Commands.AdjustPayslipKpiBonus;

public sealed class AdjustPayslipKpiBonusCommandHandler(
    IPayrollRepository payrollRepository,
    INotificationService notificationService) : IRequestHandler<AdjustPayslipKpiBonusCommand, Result<PayslipDetailDto>>
{
    public async Task<Result<PayslipDetailDto>> Handle(
        AdjustPayslipKpiBonusCommand request,
        CancellationToken cancellationToken)
    {
        if (request.KpiBonusAmount < 0)
        {
            return Result.Failure<PayslipDetailDto>(
                Error.Validation("Payroll.InvalidKpiBonusAmount", "Số tiền thưởng KPI không được nhỏ hơn 0."));
        }

        var result = await payrollRepository.AdjustPayslipKpiBonusAsync(
            request.PayslipId,
            request.KpiBonusAmount,
            request.Note,
            cancellationToken);

        if (result.IsSuccess)
        {
            await notificationService.NotifyActivityAsync(
                "Điều chỉnh thưởng KPI phiếu lương",
                $"đã điều chỉnh thưởng KPI ({NotificationFormatter.Currency(request.KpiBonusAmount)}) cho nhân viên {result.Value.EmployeeName}.",
                NotificationType.Payroll,
                cancellationToken: cancellationToken);
        }

        return result;
    }
}

