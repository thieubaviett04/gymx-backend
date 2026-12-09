using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.RegisterEmployeeFace;

public class RegisterEmployeeFaceCommandHandler(
    IEmployeeRepository employeeRepository,
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    IFaceDataRepository faceDataRepository,
    IFaceRecognitionService faceRecognitionService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RegisterEmployeeFaceCommand, Result<EmployeeFaceDetailDto>>
{
    public async Task<Result<EmployeeFaceDetailDto>> Handle(
        RegisterEmployeeFaceCommand command,
        CancellationToken cancellationToken)
    {
        var employee = await employeeRepository.GetByIdAsync(command.EmployeeId, cancellationToken);
        if (employee is null || employee.IsDeleted)
        {
            return Result.Failure<EmployeeFaceDetailDto>(EmployeeFaceErrors.EmployeeNotFound);
        }

        var user = await userRepository.GetByIdAsync(employee.UserId, cancellationToken);
        if (user is null)
        {
            return Result.Failure<EmployeeFaceDetailDto>(EmployeeFaceErrors.EmployeeNotFound);
        }

        var detectResult = await faceRecognitionService.DetectFaceAsync(command.ImageBytes, cancellationToken);
        if (detectResult.IsFailure)
        {
            return Result.Failure<EmployeeFaceDetailDto>(detectResult.Error);
        }

        var faceToken = detectResult.Value;

        var duplicateCheck = await FaceEnrollmentHelper.EnsureNoDuplicateFaceAsync(
            faceToken,
            employee.UserId,
            faceDataRepository,
            faceRecognitionService,
            employeeRepository,
            memberRepository,
            userRepository,
            unitOfWork,
            cancellationToken);
        if (duplicateCheck.IsFailure)
        {
            return Result.Failure<EmployeeFaceDetailDto>(duplicateCheck.Error);
        }

        await faceRecognitionService.AddFaceToFaceSetAsync(faceToken, cancellationToken);

        Guid? enrolledBy = Guid.TryParse(currentUserService.UserId, out var adminId) ? adminId : null;
        var encodedTemplate = FaceEnrollmentHelper.EncodeFaceTemplate(command.ImageBytes);

        var faceData = await faceDataRepository.GetByUserIdAsync(employee.UserId, cancellationToken);
        string? oldToken = faceData?.ExternalFaceId;
        if (faceData is not null)
        {
            faceData.Reenroll(faceToken, encodedTemplate, enrolledBy);
            faceDataRepository.Update(faceData);
        }
        else
        {
            faceData = FaceData.Create(employee.UserId, faceToken, encodedTemplate, enrolledBy);
            await faceDataRepository.AddAsync(faceData, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(oldToken) && oldToken != faceToken)
        {
            await faceRecognitionService.RemoveFaceFromFaceSetAsync(oldToken, cancellationToken);
        }

        await notificationService.NotifyActivityAsync(
            "Đăng ký FaceID nhân viên",
            $"Đã đăng ký khuôn mặt cho nhân viên {user.FullName} ({employee.EmployeeCode}).",
            GymX.Domain.Constants.NotificationType.System,
            cancellationToken: cancellationToken);

        var dto = await employeeRepository.GetEmployeeFaceDetailAsync(employee.Id, cancellationToken);
        return dto is null
            ? Result.Failure<EmployeeFaceDetailDto>(EmployeeFaceErrors.EmployeeNotFound)
            : Result.Success(dto);
    }
}
