using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Schedules.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.RejectWorkSchedule;

public class RejectWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RejectWorkScheduleCommand, Result<WorkScheduleStatusDto>>
{
    public async Task<Result<WorkScheduleStatusDto>> Handle(
        RejectWorkScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var schedule = await workScheduleRepository.GetByIdAsync(command.ScheduleId, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure<WorkScheduleStatusDto>(
                Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc."));
        }

        schedule.Reject(command.RejectedBy, command.Reason);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(new WorkScheduleStatusDto
        {
            Id = schedule.Id,
            Status = schedule.Status
        });
    }
}
