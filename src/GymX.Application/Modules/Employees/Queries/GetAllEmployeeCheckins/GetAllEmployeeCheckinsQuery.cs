using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetAllEmployeeCheckins;

public record GetAllEmployeeCheckinsQuery(
    string? Search = null,
    Guid? EmployeeId = null,
    string? Position = null,
    string? Status = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<Result<PagedResult<EmployeeCheckinItemDto>>>;
