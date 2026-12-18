using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Payroll.Commands.LockPayrollPeriod;

public sealed class LockPayrollPeriodCommandHandler(
    IPayrollRepository payrollRepository,
    IExpenseRepository expenseRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<LockPayrollPeriodCommand, Result<PayrollPeriodDetailDto>>
{
    public async Task<Result<PayrollPeriodDetailDto>> Handle(LockPayrollPeriodCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var currentUserId))
        {
            return Result.Failure<PayrollPeriodDetailDto>(
                Error.Unauthorized("Auth.Unauthorized", "Người dùng chưa đăng nhập hoặc thông tin xác thực không hợp lệ."));
        }

        var period = await payrollRepository.GetByIdAsync(request.PeriodId, cancellationToken);
        if (period == null)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodNotFound(request.PeriodId));
        }

        if (period.Status == PayrollPeriodStatus.Confirmed)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodAlreadyConfirmed);
        }

        if (period.Status != PayrollPeriodStatus.Calculated)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodNotCalculated);
        }

        var payslips = await payrollRepository.GetPayslipsByPeriodIdAsync(period.Id, cancellationToken);
        if (payslips.Count == 0)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodNotCalculated);
        }

        period.Confirm(currentUserId);

        foreach (var payslip in payslips)
        {
            payslip.FinalizePayslip();
        }

        await payrollRepository.FinalizePeriodRelatedRecordsAsync(period, cancellationToken);

        var totalNetSalary = payslips.Sum(p => p.TotalSalary);
        if (totalNetSalary > 0)
        {
            var expenseDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
            var expenseCode = await expenseRepository.GenerateNextExpenseCodeAsync(expenseDate, cancellationToken);
            var salaryExpense = Expense.Create(
                expenseCode,
                ExpenseCategory.Salary,
                totalNetSalary,
                expenseDate,
                $"Chi lương nhân sự kỳ {period.PeriodStart:MM/yyyy} ({payslips.Count} nhân viên)",
                currentUserId);
            await expenseRepository.AddAsync(salaryExpense, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await payrollRepository.GetPayrollPeriodDetailByIdAsync(period.Id, cancellationToken);
        if (detail == null)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodNotFound(period.Id));
        }

        await notificationService.NotifyActivityAsync(
            $"Chốt kỳ lương {detail.PeriodStart:MM/yyyy}",
            $"Đã khóa bảng lương kỳ {detail.PeriodStart:dd/MM/yyyy} - {detail.PeriodEnd:dd/MM/yyyy} cho {payslips.Count} nhân viên.",
            NotificationType.Payroll,
            cancellationToken: cancellationToken);

        var employeeUserIdsMap = await payrollRepository.GetEmployeeUserIdsMapAsync(
            payslips.Select(p => p.EmployeeId),
            cancellationToken);

        foreach (var payslip in payslips)
        {
            if (!employeeUserIdsMap.TryGetValue(payslip.EmployeeId, out var recipientUserId) || recipientUserId == Guid.Empty)
            {
                continue;
            }

            try
            {
                await notificationService.SendNotificationAsync(
                    recipientUserId,
                    $"Phiếu lương tháng {detail.PeriodStart:MM/yyyy} đã được chốt",
                    $"Quản trị viên đã chốt kỳ lương tháng {detail.PeriodStart:MM/yyyy}. Tổng lương thực nhận: {payslip.TotalSalary:N0} ₫ — {payslip.WorkedShifts} ca công. Nhấn để xem chi tiết phiếu lương.",
                    NotificationType.Payroll,
                    cancellationToken);
            }
            catch
            {
                // Không làm thất bại giao dịch chốt lương đã lưu nếu một thông báo cá nhân gặp lỗi kết nối
            }
        }

        return Result.Success(detail);
    }
}
