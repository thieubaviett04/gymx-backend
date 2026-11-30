using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberDetail;

public record GetMemberDetailQuery(Guid MemberId) : IRequest<Result<MemberDetailDto>>;
