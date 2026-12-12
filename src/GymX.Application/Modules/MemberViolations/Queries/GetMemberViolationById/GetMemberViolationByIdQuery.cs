using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.MemberViolations.Queries.GetMemberViolationById;

public sealed record GetMemberViolationByIdQuery(Guid Id) : IRequest<Result<MemberViolationDetailDto>>;
