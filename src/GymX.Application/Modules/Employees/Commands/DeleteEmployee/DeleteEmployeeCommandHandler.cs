using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.DeleteEmployee;

public class DeleteEmployeeCommandHandler(
    IEmployeeRepository employeeRepository,
    IUserRepository userRepository,
    IFaceDataRepository faceDataRepository,
    IFaceRecognitionService faceRecognitionService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteEmployeeCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        DeleteEmployeeCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null || employee.IsDeleted || employee.Position == "ADMIN")
        {
            return Result.Failure<bool>(
                Error.NotFound("Employee.NotFound", "Không tìm thấy thông tin nhân viên."));
        }

        employee.SoftDelete();
        employeeRepository.Update(employee);

        var user = await userRepository.GetByIdAsync(employee.UserId, cancellationToken);
        if (user is not null)
        {
            user.Deactivate();
            userRepository.Update(user);
        }

        string? oldFaceToken = null;
        var faceData = await faceDataRepository.GetByUserIdAsync(employee.UserId, cancellationToken);
        if (faceData is not null && faceData.Status == GymX.Domain.Constants.Identity.FaceDataStatus.Active)
        {
            oldFaceToken = faceData.ExternalFaceId;
            faceData.Deactivate();
            faceDataRepository.Update(faceData);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(oldFaceToken))
        {
            await faceRecognitionService.RemoveFaceFromFaceSetAsync(oldFaceToken, cancellationToken);
        }

        await notificationService.NotifyActivityAsync(
            "Xóa hồ sơ nhân viên",
            $"Đã xóa nhân viên {employee.EmployeeCode} ({user?.FullName ?? string.Empty}).",
            GymX.Domain.Constants.NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
