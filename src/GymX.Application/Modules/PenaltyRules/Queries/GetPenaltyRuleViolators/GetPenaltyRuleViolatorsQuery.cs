using GymX.Application.Modules.PenaltyRules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.PenaltyRules.Queries.GetPenaltyRuleViolators;

public record GetPenaltyRuleViolatorsQuery(
    Guid RuleId,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<Result<PagedResult<PenaltyRuleViolatorDto>>>;
