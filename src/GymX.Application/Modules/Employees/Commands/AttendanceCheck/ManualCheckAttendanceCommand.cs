using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public sealed record ManualCheckAttendanceCommand(
    Guid EmployeeId,
    string? Note = null) : IRequest<Result<AttendanceCheckResultDto>>;
