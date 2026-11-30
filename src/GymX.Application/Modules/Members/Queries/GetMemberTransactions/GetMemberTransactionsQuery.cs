using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberTransactions;

public record GetMemberTransactionsQuery(
    Guid MemberId,
    int PageIndex = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<MemberTransactionDto>>>;
