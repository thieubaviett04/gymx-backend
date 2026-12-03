using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.GetMembersPaged;

public record GetMembersPagedQuery(
    string? Search = null,
    string? Status = null,
    int PageIndex = 1,
    int PageSize = 20,
    string? CustomerSource = null,
    string? AttendanceLevel = null,
    string? DebtStatus = null) : IRequest<Result<PagedResult<MemberSummaryDto>>>;
