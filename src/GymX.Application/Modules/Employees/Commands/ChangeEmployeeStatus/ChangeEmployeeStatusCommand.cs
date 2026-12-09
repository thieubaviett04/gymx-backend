using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Employees.Commands.ChangeEmployeeStatus;

public sealed record ChangeEmployeeStatusCommand(Guid EmployeeId, string Status) : IRequest<Result<bool>>;
