using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberTransactions;

public class GetMemberTransactionsQueryHandler(IMemberRepository memberRepository)
    : IRequestHandler<GetMemberTransactionsQuery, Result<PagedResult<MemberTransactionDto>>>
{
    public async Task<Result<PagedResult<MemberTransactionDto>>> Handle(
        GetMemberTransactionsQuery request,
        CancellationToken cancellationToken)
    {
        var pageIndex = request.PageIndex <= 0 ? 1 : request.PageIndex;
        var pageSize = request.PageSize <= 0 ? 20 : (request.PageSize > 100 ? 100 : request.PageSize);

        var result = await memberRepository.GetTransactionsPagedAsync(
            request.MemberId,
            pageIndex,
            pageSize,
            cancellationToken);

        return Result.Success(result);
    }
}
