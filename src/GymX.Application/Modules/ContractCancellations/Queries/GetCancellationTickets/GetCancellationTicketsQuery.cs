using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Queries.GetCancellationTickets;

public sealed record GetCancellationTicketsQuery(
    string? Search,
    string? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<CancellationTicketSummaryDto>>>;
