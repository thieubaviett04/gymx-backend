using GymX.Application.Common.Exceptions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.SalaryFormulas.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Payroll;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.SalaryFormulas.Commands.CreateSalaryFormula;

public sealed class CreateSalaryFormulaCommandHandler(
    ISalaryFormulaRepository formulaRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateSalaryFormulaCommand, Result<SalaryFormulaDto>>
{
    public async Task<Result<SalaryFormulaDto>> Handle(CreateSalaryFormulaCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var currentUserId))
        {
            return Result.Failure<SalaryFormulaDto>(Error.Unauthorized("Auth.Unauthorized", "Người dùng chưa đăng nhập hoặc thông tin xác thực không hợp lệ."));
        }

        var nameExists = await formulaRepository.ExistsNameAsync(request.Name, null, cancellationToken);
        if (nameExists)
        {
            return Result.Failure<SalaryFormulaDto>(SalaryFormulaErrors.NameAlreadyExists);
        }

        // Đảm bảo mỗi đối tượng chỉ có duy nhất 1 công thức đang áp dụng tại một thời điểm
        await formulaRepository.DeactivateOtherActiveByRoleAsync(request.TargetRole, null, cancellationToken);

        var formula = SalaryFormula.Create(
            request.Name,
            request.TargetRole,
            request.BaseRateType,
            request.BaseRate,
            request.StandardWorkDays,
            request.PricePerPtSession,
            request.SalesCommissionPercent,
            request.EffectiveDate,
            currentUserId,
            request.Description);

        await formulaRepository.AddAsync(formula, cancellationToken);

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (UniqueConstraintException)
        {
            return Result.Failure<SalaryFormulaDto>(SalaryFormulaErrors.NameAlreadyExists);
        }

        var detail = await formulaRepository.GetFormulaDetailByIdAsync(formula.Id, cancellationToken);
        if (detail == null)
        {
            return Result.Failure<SalaryFormulaDto>(SalaryFormulaErrors.NotFound(formula.Id));
        }

        await notificationService.NotifyActivityAsync(
            "Thêm công thức lương mới",
            $"Đã tạo công thức lương '{detail.Name}'.",
            GymX.Domain.Constants.NotificationType.Payroll,
            cancellationToken: cancellationToken);

        return Result.Success(detail);
    }
}
