using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMemberFaceDetail;

public record GetMemberFaceDetailQuery(Guid MemberId) : IRequest<Result<MemberFaceDetailDto>>;
