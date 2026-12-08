using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public record FaceCheckAttendanceCommand(byte[] ImageBytes) : IRequest<Result<AttendanceCheckResultDto>>;

public class FaceCheckAttendanceCommandHandler(
    IEmployeeRepository employeeRepository,
    IFaceDataRepository faceDataRepository,
    IFaceRecognitionService faceRecognitionService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<FaceCheckAttendanceCommand, Result<AttendanceCheckResultDto>>
{
    private const double MinConfidence = FaceEnrollmentHelper.DuplicateConfidenceThreshold;
    private const double HighConfidenceShortCircuit = FaceEnrollmentHelper.HighConfidenceShortCircuitThreshold;

    public async Task<Result<AttendanceCheckResultDto>> Handle(
        FaceCheckAttendanceCommand command,
        CancellationToken cancellationToken)
    {
        var activeEmployeeFaces = await employeeRepository.GetActiveEmployeesWithFaceAsync(cancellationToken);
        if (activeEmployeeFaces.Count == 0)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.NotFound(
                    "Attendance.NoEnrolledEmployees",
                    "Chưa có dữ liệu khuôn mặt nhân viên."));
        }

        var detectResult = await faceRecognitionService.DetectFaceAsync(command.ImageBytes, cancellationToken);
        if (detectResult.IsFailure)
        {
            return Result.Failure<AttendanceCheckResultDto>(detectResult.Error);
        }

        var capturedToken = detectResult.Value;
        var byFaceToken = activeEmployeeFaces
            .Where(x => !string.IsNullOrWhiteSpace(x.FaceData.ExternalFaceId))
            .GroupBy(x => x.FaceData.ExternalFaceId!)
            .ToDictionary(g => g.Key, g => g.First());

        (Employee Employee, User User, double Confidence)? matched = null;

        var searchResult = await faceRecognitionService.SearchFacesInFaceSetAsync(capturedToken, 5, cancellationToken);
        if (searchResult.IsSuccess)
        {
            foreach (var match in searchResult.Value.OrderByDescending(m => m.Confidence))
            {
                if (match.Confidence >= MinConfidence && byFaceToken.TryGetValue(match.FaceToken, out var empEntry))
                {
                    matched = (empEntry.Employee, empEntry.User, match.Confidence);
                    break;
                }
            }
        }

        if (matched is null)
        {
            double bestConfidence = 0;
            (Employee Employee, User User, FaceData FaceData)? bestEntry = null;

            foreach (var entry in activeEmployeeFaces)
            {
                var compareResult = await FaceEnrollmentHelper.CompareWithAutoRefreshAsync(
                    capturedToken,
                    entry.FaceData,
                    faceRecognitionService,
                    faceDataRepository,
                    unitOfWork,
                    cancellationToken);

                if (compareResult.IsSuccess && compareResult.Value > bestConfidence)
                {
                    bestConfidence = compareResult.Value;
                    bestEntry = entry;

                    if (bestConfidence >= HighConfidenceShortCircuit)
                    {
                        break;
                    }
                }
            }

            if (bestEntry is not null && bestConfidence >= MinConfidence)
            {
                matched = (bestEntry.Value.Employee, bestEntry.Value.User, bestConfidence);
            }
        }

        if (matched is null)
        {
            return Result.Failure<AttendanceCheckResultDto>(
                Error.NotFound(
                    "Attendance.FaceNotMatched",
                    "Không nhận diện được khuôn mặt phù hợp."));
        }

        return await EmployeeAttendanceCheckHelper.ProcessCheckAsync(
            matched.Value.Employee,
            matched.Value.User,
            AttendanceMethod.FaceRecognition,
            employeeRepository,
            unitOfWork,
            notificationService,
            Math.Round(matched.Value.Confidence, 1),
            note: null,
            cancellationToken);
    }
}
