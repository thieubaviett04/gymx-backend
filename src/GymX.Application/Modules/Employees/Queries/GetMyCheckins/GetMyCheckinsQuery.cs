using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetMyCheckins;

public record GetMyCheckinsQuery(
    int PageIndex = 1,
    int PageSize = 10,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? Status = null,
    string? Search = null) : IRequest<Result<PagedResult<EmployeeCheckinItemDto>>>;
