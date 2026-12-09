using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Queries.GetFreezeTickets;

public sealed record GetFreezeTicketsQuery(
    string? Search,
    string? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<FreezeTicketSummaryDto>>>;
