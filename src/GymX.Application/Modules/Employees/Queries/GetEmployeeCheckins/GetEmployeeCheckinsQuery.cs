using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetEmployeeCheckins;

public record GetEmployeeCheckinsQuery(
    Guid EmployeeId,
    int PageIndex = 1,
    int PageSize = 10,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Status = null) : IRequest<Result<PagedResult<EmployeeCheckinItemDto>>>;
