using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.ApproveWorkSchedule;

public class ApproveWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IGenericRepository<ShiftDefinition> shiftRepository,
    IEmployeeRepository employeeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ApproveWorkScheduleCommand, Result<WorkScheduleStatusDto>>
{
    public async Task<Result<WorkScheduleStatusDto>> Handle(
        ApproveWorkScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var schedule = await workScheduleRepository.GetByIdAsync(command.ScheduleId, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc."));
        }

        if (schedule.Status == ScheduleStatus.Approved)
        {
            var currentDto = await workScheduleRepository.GetStatusDtoByIdAsync(schedule.Id, cancellationToken);
            return currentDto is null
                ? Result.Failure<WorkScheduleStatusDto>(ScheduleErrors.NotFound)
                : Result.Success(currentDto);
        }

        if (schedule.Status != ScheduleStatus.Registered)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.NotPending", "Chỉ có thể duyệt ca làm việc đang ở trạng thái chờ duyệt."));
        }

        var shift = await shiftRepository.GetByIdAsync(schedule.ShiftId, cancellationToken);
        if (shift is null || shift.Status != "ACTIVE")
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Shift.Inactive", "Ca làm việc không tồn tại hoặc đã ngưng hoạt động."));
        }

        var maxEmployees = shift.MaxEmployees;

        var approvedCount = await workScheduleRepository.CountApprovedByShiftAndDateAsync(
            schedule.ShiftId, schedule.WorkDate, cancellationToken);

        if (approvedCount >= maxEmployees)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.Conflict("Schedule.ShiftFull", "Ca làm việc đã đủ số lượng nhân sự tối đa theo quy định."));
        }

        schedule.Approve(command.ApprovedBy);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var employee = await employeeRepository.GetByIdAsync(schedule.EmployeeId, cancellationToken);
        var employeeTarget = employee is not null ? $"nhân viên {employee.EmployeeCode}" : "nhân sự";
        await notificationService.NotifyActivityAsync(
            "Duyệt ca làm việc",
            $"đã duyệt {shift.Name} ngày {schedule.WorkDate:dd/MM/yyyy} cho {employeeTarget}.",
            NotificationType.Schedule,
            additionalRecipientUserIds: employee is not null ? [employee.UserId] : null,
            cancellationToken: cancellationToken);

        var dto = await workScheduleRepository.GetStatusDtoByIdAsync(schedule.Id, cancellationToken);
        return dto is null
            ? Result.Failure<WorkScheduleStatusDto>(ScheduleErrors.NotFound)
            : Result.Success(dto);
    }
}
