using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Attendance;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.BulkApproveWorkSchedules;

public class BulkApproveWorkSchedulesCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IGenericRepository<ShiftDefinition> shiftRepository,
    IEmployeeRepository employeeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<BulkApproveWorkSchedulesCommand, Result<BulkApproveResultDto>>
{
    public async Task<Result<BulkApproveResultDto>> Handle(
        BulkApproveWorkSchedulesCommand command,
        CancellationToken cancellationToken)
    {
        var distinctIds = command.Ids.Distinct().ToList();
        var schedules = await workScheduleRepository.GetByIdsAsync(distinctIds, cancellationToken);
        var schedulesDict = schedules.ToDictionary(s => s.Id);

        var shifts = await shiftRepository.GetAllAsync(cancellationToken);
        var activeShiftCapacityDict = shifts
            .Where(s => s.Status == "ACTIVE")
            .ToDictionary(s => s.Id, s => s.MaxEmployees);

        var approvedCountByShiftDate = new Dictionary<(Guid ShiftId, DateOnly WorkDate), int>();

        var resultItems = new List<BulkApproveResultItemDto>();
        var approvedTotal = 0;
        var newlyApprovedTotal = 0;
        var failedTotal = 0;

        foreach (var id in distinctIds)
        {
            if (!schedulesDict.TryGetValue(id, out var schedule))
            {
                resultItems.Add(new BulkApproveResultItemDto
                {
                    ScheduleId = id,
                    Success = false,
                    ErrorCode = "Schedule.NotFound"
                });
                failedTotal++;
                continue;
            }

            if (schedule.Status == ScheduleStatus.Approved)
            {
                resultItems.Add(new BulkApproveResultItemDto
                {
                    ScheduleId = id,
                    Success = true,
                    ErrorCode = null
                });
                approvedTotal++;
                continue;
            }

            if (schedule.Status != ScheduleStatus.Registered)
            {
                resultItems.Add(new BulkApproveResultItemDto
                {
                    ScheduleId = id,
                    Success = false,
                    ErrorCode = "Schedule.NotPending"
                });
                failedTotal++;
                continue;
            }

            if (!activeShiftCapacityDict.TryGetValue(schedule.ShiftId, out var maxEmployees))
            {
                resultItems.Add(new BulkApproveResultItemDto
                {
                    ScheduleId = id,
                    Success = false,
                    ErrorCode = "Shift.Inactive"
                });
                failedTotal++;
                continue;
            }

            var key = (schedule.ShiftId, schedule.WorkDate);
            if (!approvedCountByShiftDate.ContainsKey(key))
            {
                approvedCountByShiftDate[key] = await workScheduleRepository.CountApprovedByShiftAndDateAsync(
                    schedule.ShiftId, schedule.WorkDate, cancellationToken);
            }

            if (approvedCountByShiftDate[key] >= maxEmployees)
            {
                resultItems.Add(new BulkApproveResultItemDto
                {
                    ScheduleId = id,
                    Success = false,
                    ErrorCode = "Schedule.ShiftFull"
                });
                failedTotal++;
                continue;
            }

            schedule.Approve(command.ApprovedBy);
            approvedCountByShiftDate[key]++;
            approvedTotal++;
            newlyApprovedTotal++;

            resultItems.Add(new BulkApproveResultItemDto
            {
                ScheduleId = id,
                Success = true,
                ErrorCode = null
            });
        }

        if (newlyApprovedTotal > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);

            var approvedEmployeeIds = resultItems
                .Where(r => r.Success && schedulesDict.TryGetValue(r.ScheduleId, out var s) && s.Status == ScheduleStatus.Approved)
                .Select(r => schedulesDict[r.ScheduleId].EmployeeId)
                .Distinct()
                .ToList();

            var recipientUserIds = new List<Guid>();
            foreach (var empId in approvedEmployeeIds)
            {
                var emp = await employeeRepository.GetByIdAsync(empId, cancellationToken);
                if (emp is not null)
                {
                    recipientUserIds.Add(emp.UserId);
                }
            }

            await notificationService.NotifyActivityAsync(
                "Duyệt hàng loạt ca làm việc",
                $"Đã duyệt thành công {newlyApprovedTotal} ca làm việc mới (tổng xử lý {distinctIds.Count} ca).",
                NotificationType.Schedule,
                additionalRecipientUserIds: recipientUserIds,
                cancellationToken: cancellationToken);
        }

        return Result.Success(new BulkApproveResultDto
        {
            TotalRequested = distinctIds.Count,
            ApprovedCount = approvedTotal,
            FailedCount = failedTotal,
            Items = resultItems
        });
    }
}
