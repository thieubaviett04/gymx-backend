using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public sealed record FaceCheckAttendanceCommand(byte[] ImageBytes) : IRequest<Result<AttendanceCheckResultDto>>;
