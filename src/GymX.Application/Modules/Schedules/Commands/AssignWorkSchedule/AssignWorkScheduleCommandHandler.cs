using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.AssignWorkSchedule;

public class AssignWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IEmployeeRepository employeeRepository,
    IGenericRepository<ShiftDefinition> shiftRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<AssignWorkScheduleCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        AssignWorkScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<Guid>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy thông tin nhân viên."));
        }

        if (employee.EmploymentStatus != EmployeeStatus.Active)
        {
            return Result.Failure<Guid>(
                Error.Conflict("Employee.Inactive", "Chỉ có thể phân công cho nhân viên đang làm việc."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        if (command.WorkDate < vnToday)
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.PastDate", "Không thể phân công ca làm việc cho ngày trong quá khứ."));
        }

        var shift = await shiftRepository.GetByIdAsync(command.ShiftId, cancellationToken);
        if (shift is null || shift.Status != "ACTIVE")
        {
            return Result.Failure<Guid>(
                Error.NotFound("Shift.NotFound", "Không tìm thấy ca làm việc hoặc ca đã ngưng hoạt động."));
        }

        var existing = await workScheduleRepository.GetExistingEntryAsync(
            command.EmployeeId, command.ShiftId, command.WorkDate, cancellationToken);

        if (existing is not null &&
            existing.Status is not (ScheduleStatus.Cancelled or ScheduleStatus.Rejected))
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.DuplicateEntry", "Nhân viên đã được phân công hoặc đã có lịch ở ca làm việc này."));
        }

        var approvedCount = await workScheduleRepository.CountApprovedByShiftAndDateAsync(
            command.ShiftId, command.WorkDate, cancellationToken);

        if (approvedCount >= shift.MaxEmployees)
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.ShiftFull", "Ca làm việc đã đủ số lượng nhân sự tối đa theo quy định."));
        }

        if (existing is not null)
        {
            existing.ReopenAsApproved(command.ApprovedBy, command.Note);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            await notificationService.NotifyActivityAsync(
                "Phân công ca làm việc",
                $"Đã phân công {shift.Name} ngày {command.WorkDate:dd/MM/yyyy} cho nhân viên {employee.EmployeeCode}.",
                NotificationType.Schedule,
                additionalRecipientUserIds: [employee.UserId],
                cancellationToken: cancellationToken);

            return Result.Success(existing.Id);
        }

        var schedule = EmployeeWorkSchedule.CreateApproved(
            command.EmployeeId,
            command.ShiftId,
            command.WorkDate,
            command.ApprovedBy,
            command.Note);

        await workScheduleRepository.AddAsync(schedule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Phân công ca làm việc",
            $"Đã phân công {shift.Name} ngày {command.WorkDate:dd/MM/yyyy} cho nhân viên {employee.EmployeeCode}.",
            NotificationType.Schedule,
            additionalRecipientUserIds: [employee.UserId],
            cancellationToken: cancellationToken);

        return Result.Success(schedule.Id);
    }
}
