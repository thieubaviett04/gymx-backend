using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.SalaryFormulas.Commands.DeleteSalaryFormula;

public sealed record DeleteSalaryFormulaCommand(Guid Id) : IRequest<Result>;
