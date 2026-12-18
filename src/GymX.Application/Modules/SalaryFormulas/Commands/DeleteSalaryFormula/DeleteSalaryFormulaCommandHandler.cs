using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.SalaryFormulas.Commands.DeleteSalaryFormula;

public sealed class DeleteSalaryFormulaCommandHandler(
    ISalaryFormulaRepository formulaRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<DeleteSalaryFormulaCommand, Result>
{
    public async Task<Result> Handle(DeleteSalaryFormulaCommand request, CancellationToken cancellationToken)
    {
        var formula = await formulaRepository.GetByIdAsync(request.Id, cancellationToken);
        if (formula == null)
        {
            return Result.Failure(SalaryFormulaErrors.NotFound(request.Id));
        }

        if (string.Equals(formula.Status, EmployeeStatus.Active, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(SalaryFormulaErrors.CannotDeleteActive);
        }

        var isReferenced = await formulaRepository.IsReferencedByAnyPayrollPeriodAsync(formula.Id, cancellationToken);
        if (isReferenced)
        {
            return Result.Failure(SalaryFormulaErrors.CannotDeleteInUse);
        }

        var formulaName = formula.Name;
        formulaRepository.Delete(formula);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Xóa công thức lương",
            $"đã xóa công thức lương '{formulaName}'.",
            NotificationType.Payroll,
            cancellationToken: cancellationToken);

        return Result.Success();
    }
}
