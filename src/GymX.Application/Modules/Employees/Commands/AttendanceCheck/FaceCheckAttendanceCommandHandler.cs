using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public sealed class FaceCheckAttendanceCommandHandler(
    IEmployeeRepository employeeRepository,
    IFaceDataRepository faceDataRepository,
    IFaceRecognitionService faceRecognitionService,
    IAttendanceCheckService attendanceCheckService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<FaceCheckAttendanceCommand, Result<AttendanceCheckResultDto>>
{
    public async Task<Result<AttendanceCheckResultDto>> Handle(
        FaceCheckAttendanceCommand command,
        CancellationToken cancellationToken)
    {
        var activeEmployeeFaces = await employeeRepository.GetActiveEmployeesWithFaceAsync(cancellationToken);
        if (activeEmployeeFaces.Count == 0)
        {
            return Result.Failure<AttendanceCheckResultDto>(AttendanceErrors.NoEnrolledEmployees);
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
                if (match.Confidence >= FaceRecognitionDefaults.DuplicateConfidenceThreshold &&
                    byFaceToken.TryGetValue(match.FaceToken, out var empEntry))
                {
                    matched = (empEntry.Employee, empEntry.User, match.Confidence);
                    break;
                }
            }
        }

        if (matched is null)
        {
            var bestConfidence = 0d;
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

                    if (bestConfidence >= FaceRecognitionDefaults.HighConfidenceShortCircuitThreshold)
                    {
                        break;
                    }
                }
            }

            if (bestEntry.HasValue && bestConfidence >= FaceRecognitionDefaults.DuplicateConfidenceThreshold)
            {
                matched = (bestEntry.Value.Employee, bestEntry.Value.User, bestConfidence);
            }
        }

        if (matched is null)
        {
            return Result.Failure<AttendanceCheckResultDto>(AttendanceErrors.FaceNotMatched);
        }

        return await attendanceCheckService.ProcessCheckAsync(
            matched.Value.Employee,
            matched.Value.User,
            GymX.Domain.Constants.AttendanceMethod.FaceRecognition,
            confidence: matched.Value.Confidence,
            note: null,
            cancellationToken);
    }
}
