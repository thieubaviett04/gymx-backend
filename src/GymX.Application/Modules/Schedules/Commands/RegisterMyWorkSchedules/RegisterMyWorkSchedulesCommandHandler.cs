using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.RegisterMyWorkSchedules;

public class RegisterMyWorkSchedulesCommandHandler(
    ICurrentUserService currentUserService,
    IEmployeeRepository employeeRepository,
    IWorkScheduleRepository workScheduleRepository,
    IGenericRepository<ShiftDefinition> shiftRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RegisterMyWorkSchedulesCommand, Result<RegisterMySchedulesResultDto>>
{
    public async Task<Result<RegisterMySchedulesResultDto>> Handle(
        RegisterMyWorkSchedulesCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<RegisterMySchedulesResultDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để đăng ký ca làm việc."));
        }

        var employee = await employeeRepository.GetByUserIdAsync(userId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<RegisterMySchedulesResultDto>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy hồ sơ nhân viên của bạn."));
        }

        if (employee.EmploymentStatus != EmployeeStatus.Active)
        {
            return Result.Failure<RegisterMySchedulesResultDto>(
                Error.Conflict("Employee.Inactive", "Chỉ nhân viên đang làm việc mới có thể đăng ký ca."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var createdIds = new List<Guid>();
        var skippedReasons = new List<string>();
        var registeredDatesInRequest = new HashSet<DateOnly>();
        var uniqueItems = command.Items
            .GroupBy(i => (i.ShiftId, i.WorkDate))
            .Select(g => g.First())
            .ToList();

        foreach (var item in uniqueItems)
        {
            if (item.WorkDate < vnToday)
            {
                skippedReasons.Add($"Ngày {item.WorkDate:dd/MM/yyyy} đã ở trong quá khứ.");
                continue;
            }

            if (registeredDatesInRequest.Contains(item.WorkDate))
            {
                skippedReasons.Add($"Ngày {item.WorkDate:dd/MM/yyyy} chỉ được tự đăng ký tối đa 1 ca làm việc.");
                continue;
            }

            var shift = await shiftRepository.GetByIdAsync(item.ShiftId, cancellationToken);
            if (shift is null || shift.Status != "ACTIVE")
            {
                skippedReasons.Add($"Ca làm việc ngày {item.WorkDate:dd/MM/yyyy} không tồn tại hoặc đã ngưng áp dụng.");
                continue;
            }

            var existing = await workScheduleRepository.GetExistingEntryAsync(
                employee.Id, item.ShiftId, item.WorkDate, cancellationToken);

            if (existing is not null &&
                existing.Status is not (ScheduleStatus.Cancelled or ScheduleStatus.Rejected))
            {
                skippedReasons.Add($"{shift.Name} ngày {item.WorkDate:dd/MM/yyyy} đã được đăng ký trước đó.");
                continue;
            }

            // Mỗi nhân viên chỉ được tự đăng ký tối đa 1 ca/ngày; nếu phát sinh ca bổ sung do Quản trị viên phân công
            var hasOtherShiftOnDate = await workScheduleRepository.HasActiveScheduleOnDateAsync(
                employee.Id, item.WorkDate, cancellationToken);

            if (hasOtherShiftOnDate)
            {
                skippedReasons.Add($"Ngày {item.WorkDate:dd/MM/yyyy} bạn đã có ca làm việc. Nếu phát sinh thêm ca, vui lòng liên hệ Quản trị viên để phân công bổ sung.");
                continue;
            }

            var approvedCount = await workScheduleRepository.CountApprovedByShiftAndDateAsync(
                item.ShiftId, item.WorkDate, cancellationToken);

            if (approvedCount >= shift.MaxEmployees)
            {
                skippedReasons.Add($"{shift.Name} ngày {item.WorkDate:dd/MM/yyyy} đã đủ nhân sự tối đa.");
                continue;
            }

            if (existing is not null)
            {
                existing.ReopenAsRegistered(item.Note?.Trim());
                createdIds.Add(existing.Id);
            }
            else
            {
                var schedule = EmployeeWorkSchedule.Create(
                    employee.Id,
                    item.ShiftId,
                    item.WorkDate,
                    item.Note?.Trim());

                await workScheduleRepository.AddAsync(schedule, cancellationToken);
                createdIds.Add(schedule.Id);
            }

            registeredDatesInRequest.Add(item.WorkDate);
        }

        if (createdIds.Count == 0)
        {
            var reason = skippedReasons.Count > 0
                ? string.Join(" ", skippedReasons)
                : "Không có ca làm việc hợp lệ để đăng ký.";
            return Result.Failure<RegisterMySchedulesResultDto>(
                Error.Conflict("Schedule.RegisterFailed", reason));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Đăng ký ca làm việc mới",
            $"Nhân viên {employee.EmployeeCode} vừa gửi đăng ký {createdIds.Count} ca làm việc chờ phê duyệt.",
            NotificationType.Schedule,
            cancellationToken: cancellationToken);

        return Result.Success(new RegisterMySchedulesResultDto(createdIds.Count, createdIds, skippedReasons));
    }
}
