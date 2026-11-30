using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberCheckins;

public record GetMemberCheckinsQuery(
    Guid MemberId,
    int PageIndex = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<MemberCheckinDto>>>;
