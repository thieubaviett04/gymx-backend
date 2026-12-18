using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payroll.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Payroll.Commands.UnlockPayrollPeriod;

public sealed class UnlockPayrollPeriodCommandHandler(
    IPayrollRepository payrollRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<UnlockPayrollPeriodCommand, Result<PayrollPeriodDetailDto>>
{
    public async Task<Result<PayrollPeriodDetailDto>> Handle(UnlockPayrollPeriodCommand request, CancellationToken cancellationToken)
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

        if (period.Status != PayrollPeriodStatus.Confirmed)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodNotConfirmed);
        }

        var payslips = await payrollRepository.GetPayslipsByPeriodIdAsync(period.Id, cancellationToken);

        period.Reopen();

        foreach (var payslip in payslips)
        {
            payslip.MarkAsAdjusting();
        }

        await payrollRepository.ReopenPeriodRelatedRecordsAsync(period, currentUserId, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await payrollRepository.GetPayrollPeriodDetailByIdAsync(period.Id, cancellationToken);
        if (detail == null)
        {
            return Result.Failure<PayrollPeriodDetailDto>(PayrollErrors.PeriodNotFound(period.Id));
        }

        await notificationService.NotifyActivityAsync(
            $"Mở khóa kỳ lương {detail.PeriodStart:MM/yyyy}",
            $"Đã mở khóa bảng lương kỳ {detail.PeriodStart:dd/MM/yyyy} - {detail.PeriodEnd:dd/MM/yyyy} để cho phép điều chỉnh và tính lại.",
            NotificationType.Payroll,
            cancellationToken: cancellationToken);

        var employeeUserIdsMap = await payrollRepository.GetEmployeeUserIdsMapAsync(
            payslips.Select(p => p.EmployeeId),
            cancellationToken);

        var recipientUserIds = employeeUserIdsMap.Values
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        if (recipientUserIds.Count > 0)
        {
            try
            {
                await notificationService.SendBatchNotificationsAsync(
                    recipientUserIds,
                    $"Kỳ lương tháng {detail.PeriodStart:MM/yyyy} đang được điều chỉnh",
                    $"Quản trị viên vừa mở khóa kỳ lương tháng {detail.PeriodStart:MM/yyyy} để rà soát và cập nhật lại số liệu. Phiếu lương của bạn sẽ được cập nhật chính thức sau khi chốt lại.",
                    NotificationType.Payroll,
                    cancellationToken);
            }
            catch
            {
                // Không làm thất bại thao tác mở khóa đã lưu nếu thông báo gặp sự cố kết nối
            }
        }

        return Result.Success(detail);
    }
}
