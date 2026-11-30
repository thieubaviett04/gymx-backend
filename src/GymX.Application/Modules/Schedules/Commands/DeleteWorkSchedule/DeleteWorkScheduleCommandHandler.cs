using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.DeleteWorkSchedule;

public class DeleteWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteWorkScheduleCommand, Result>
{
    public async Task<Result> Handle(
        DeleteWorkScheduleCommand command,
        CancellationToken cancellationToken)
    {
        var schedule = await workScheduleRepository.GetByIdAsync(command.ScheduleId, cancellationToken);
        if (schedule is null)
        {
            return Result.Failure(Error.NotFound("Schedule.NotFound", "Không tìm thấy ca làm việc."));
        }

        workScheduleRepository.Delete(schedule);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
