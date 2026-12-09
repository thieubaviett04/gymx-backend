using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.ReplaceWorkScheduleEmployee;

public class ReplaceWorkScheduleEmployeeCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IEmployeeRepository employeeRepository,
    IGenericRepository<ShiftDefinition> shiftRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ReplaceWorkScheduleEmployeeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(
        ReplaceWorkScheduleEmployeeCommand command,
        CancellationToken cancellationToken)
    {
        var oldSchedule = await workScheduleRepository.GetByIdAsync(command.ScheduleId, cancellationToken);
        if (oldSchedule is null)
        {
            return Result.Failure<Guid>(
                Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc cần thay đổi."));
        }

        if (oldSchedule.Status is not (ScheduleStatus.Approved or ScheduleStatus.Registered))
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.InvalidState", "Chỉ có thể đổi nhân sự cho ca Đang chờ duyệt hoặc Đã duyệt."));
        }

        var hasAttendance = await workScheduleRepository.HasAttendanceRecordAsync(oldSchedule.Id, cancellationToken);
        if (hasAttendance)
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.HasAttendance", "Ca làm đã ghi nhận chấm công, không thể đổi nhân sự."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        if (oldSchedule.WorkDate < vnToday)
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.PastDate", "Không thể đổi nhân sự cho ngày trong quá khứ."));
        }

        if (command.NewEmployeeId == oldSchedule.EmployeeId)
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.SameEmployee", "Nhân viên thay thế phải khác nhân viên hiện tại."));
        }

        var newEmployee = await employeeRepository.GetByIdAsync(command.NewEmployeeId, cancellationToken);
        if (newEmployee is null || newEmployee.IsDeleted)
        {
            return Result.Failure<Guid>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy thông tin nhân viên thay thế."));
        }

        if (newEmployee.EmploymentStatus != EmployeeStatus.Active)
        {
            return Result.Failure<Guid>(
                Error.Conflict("Employee.Inactive", "Chỉ có thể phân công cho nhân viên đang làm việc."));
        }

        var shift = await shiftRepository.GetByIdAsync(oldSchedule.ShiftId, cancellationToken);
        if (shift is null || shift.Status != "ACTIVE")
        {
            return Result.Failure<Guid>(
                Error.Conflict("Shift.Inactive", "Ca làm việc không còn hoạt động."));
        }

        var existingForNewEmployee = await workScheduleRepository.GetExistingEntryAsync(
            command.NewEmployeeId, oldSchedule.ShiftId, oldSchedule.WorkDate, cancellationToken);

        if (existingForNewEmployee is not null &&
            existingForNewEmployee.Status is not (ScheduleStatus.Cancelled or ScheduleStatus.Rejected))
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.DuplicateEntry", "Nhân viên thay thế đã có lịch ở ca làm việc này."));
        }

        // If replacing a pending (not yet approved) slot, verify capacity won't exceed max
        if (oldSchedule.Status == ScheduleStatus.Registered)
        {
            var approvedCount = await workScheduleRepository.CountApprovedByShiftAndDateAsync(
                oldSchedule.ShiftId, oldSchedule.WorkDate, cancellationToken);
            if (approvedCount >= shift.MaxEmployees)
            {
                return Result.Failure<Guid>(
                    Error.Conflict("Schedule.ShiftFull", "Ca làm việc đã đủ định biên nhân sự."));
            }
        }

        oldSchedule.Cancel();

        Guid replacementId;
        if (existingForNewEmployee is not null)
        {
            existingForNewEmployee.ReopenAsApproved(command.ApprovedBy, command.Note);
            replacementId = existingForNewEmployee.Id;
        }
        else
        {
            var replacement = EmployeeWorkSchedule.CreateApproved(
                command.NewEmployeeId,
                oldSchedule.ShiftId,
                oldSchedule.WorkDate,
                command.ApprovedBy,
                command.Note);
            await workScheduleRepository.AddAsync(replacement, cancellationToken);
            replacementId = replacement.Id;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var oldEmployee = await employeeRepository.GetByIdAsync(oldSchedule.EmployeeId, cancellationToken);
        var affectedUserIds = new List<Guid> { newEmployee.UserId };
        if (oldEmployee is not null)
        {
            affectedUserIds.Add(oldEmployee.UserId);
        }

        var oldEmployeeCode = oldEmployee?.EmployeeCode ?? "nhân sự cũ";
        await notificationService.NotifyActivityAsync(
            "Đổi nhân sự ca làm việc",
            $"đã chuyển {shift.Name} ngày {oldSchedule.WorkDate:dd/MM/yyyy} từ {oldEmployeeCode} sang {newEmployee.EmployeeCode}.",
            NotificationType.Schedule,
            additionalRecipientUserIds: affectedUserIds,
            cancellationToken: cancellationToken);

        return Result.Success(replacementId);
    }
}
