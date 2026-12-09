using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Queries.GetRenewalTickets;

public sealed record GetRenewalTicketsQuery(
    string? Search,
    string? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 20) : IRequest<Result<PagedResult<RenewalTicketSummaryDto>>>;
