using GymX.Application.Modules.Employees.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Queries.GetEmployeeLookup;

public record GetEmployeeLookupQuery(string? Positions = null) : IRequest<Result<List<EmployeeLookupDto>>>;
