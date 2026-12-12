using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.PenaltyRules.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.PenaltyRules.Queries.GetPenaltyRuleViolators;

public class GetPenaltyRuleViolatorsQueryHandler(IPenaltyRuleRepository penaltyRuleRepository)
    : IRequestHandler<GetPenaltyRuleViolatorsQuery, Result<PagedResult<PenaltyRuleViolatorDto>>>
{
    public async Task<Result<PagedResult<PenaltyRuleViolatorDto>>> Handle(
        GetPenaltyRuleViolatorsQuery request,
        CancellationToken cancellationToken)
    {
        var rule = await penaltyRuleRepository.GetByIdAsync(request.RuleId, cancellationToken);
        if (rule is null || rule.IsDeleted)
        {
            return Result.Failure<PagedResult<PenaltyRuleViolatorDto>>(
                Error.NotFound("PenaltyRule.NotFound", "Không tìm thấy thông tin quy định phạt."));
        }

        var pageIndex = Math.Max(1, request.PageIndex);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var paged = await penaltyRuleRepository.GetRuleViolatorsPagedAsync(
            request.RuleId,
            pageIndex,
            pageSize,
            cancellationToken);

        return Result.Success(paged);
    }
}
