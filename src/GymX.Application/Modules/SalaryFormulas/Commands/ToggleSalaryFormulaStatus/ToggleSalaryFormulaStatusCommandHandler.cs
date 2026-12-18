using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.SalaryFormulas.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.SalaryFormulas.Commands.ToggleSalaryFormulaStatus;

public sealed class ToggleSalaryFormulaStatusCommandHandler(
    ISalaryFormulaRepository formulaRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<ToggleSalaryFormulaStatusCommand, Result<SalaryFormulaDto>>
{
    public async Task<Result<SalaryFormulaDto>> Handle(ToggleSalaryFormulaStatusCommand request, CancellationToken cancellationToken)
    {
        var formula = await formulaRepository.GetByIdAsync(request.Id, cancellationToken);
        if (formula == null)
        {
            return Result.Failure<SalaryFormulaDto>(SalaryFormulaErrors.NotFound(request.Id));
        }

        if (request.IsActive)
        {
            await formulaRepository.DeactivateOtherActiveByRoleAsync(formula.TargetRole, formula.Id, cancellationToken);
            formula.Activate();
        }
        else
        {
            formula.Deactivate();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await formulaRepository.GetFormulaDetailByIdAsync(formula.Id, cancellationToken);
        if (detail == null)
        {
            return Result.Failure<SalaryFormulaDto>(SalaryFormulaErrors.NotFound(formula.Id));
        }

        await notificationService.NotifyActivityAsync(
            request.IsActive ? "Kích hoạt công thức lương" : "Tạm ngưng công thức lương",
            $"đã chuyển công thức lương '{detail.Name}' sang trạng thái {(request.IsActive ? "Đang áp dụng" : "Ngưng áp dụng")}.",
            GymX.Domain.Constants.NotificationType.Payroll,
            cancellationToken: cancellationToken);

        return Result.Success(detail);
    }
}
