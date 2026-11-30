using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Attendance;
using MediatR;

namespace GymX.Application.Modules.Schedules.Commands.AssignWorkSchedule;

public class AssignWorkScheduleCommandHandler(
    IWorkScheduleRepository workScheduleRepository,
    IEmployeeRepository employeeRepository,
    IGenericRepository<ShiftDefinition> shiftRepository,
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

        var shift = await shiftRepository.GetByIdAsync(command.ShiftId, cancellationToken);
        if (shift is null || shift.Status != "ACTIVE")
        {
            return Result.Failure<Guid>(
                Error.NotFound("Shift.NotFound", "Không tìm thấy ca làm việc hoặc ca đã ngưng hoạt động."));
        }

        var exists = await workScheduleRepository.ExistsDuplicateAsync(
            command.EmployeeId, command.ShiftId, command.WorkDate, cancellationToken);

        if (exists)
        {
            return Result.Failure<Guid>(
                Error.Conflict("Schedule.DuplicateEntry", "Nhân viên đã được phân công hoặc đăng ký ca làm việc này."));
        }

        var schedule = EmployeeWorkSchedule.Create(
            command.EmployeeId,
            command.ShiftId,
            command.WorkDate,
            command.Note);

        await workScheduleRepository.AddAsync(schedule, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(schedule.Id);
    }
}
