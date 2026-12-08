using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.ChangeEmployeeStatus;

public record ChangeEmployeeStatusCommand(Guid EmployeeId, string Status) : IRequest<Result<bool>>;

public class ChangeEmployeeStatusCommandHandler(
    IEmployeeRepository employeeRepository,
    IUserRepository userRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ChangeEmployeeStatusCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(ChangeEmployeeStatusCommand command, CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<bool>(Error.NotFound("Employee.NotFound", "Không tìm thấy nhân viên."));
        }

        var upper = command.Status.Trim().ToUpperInvariant();
        if (upper != EmployeeStatus.Active && upper != EmployeeStatus.OnLeave && upper != EmployeeStatus.Inactive)
        {
            return Result.Failure<bool>(Error.Validation("Employee.InvalidStatus", "Trạng thái nhân viên không hợp lệ."));
        }

        employee.UpdateStatus(upper);

        var user = await userRepository.GetByIdAsync(employee.UserId, cancellationToken);
        if (user is not null)
        {
            user.SetAccountStatus(upper == EmployeeStatus.Active ? AccountStatus.Active : AccountStatus.Inactive);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var employeeName = string.IsNullOrWhiteSpace(user?.FullName) ? string.Empty : $" ({user.FullName})";
        await notificationService.NotifyActivityAsync(
            "Thay đổi trạng thái nhân sự",
            $"đã chuyển trạng thái nhân viên {employee.EmployeeCode}{employeeName} sang {NotificationFormatter.Status(upper)}.",
            NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
