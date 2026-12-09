using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetEmployeeCheckinById;

public record GetEmployeeCheckinByIdQuery(Guid AttendanceId)
    : IRequest<Result<EmployeeCheckinItemDto>>;
