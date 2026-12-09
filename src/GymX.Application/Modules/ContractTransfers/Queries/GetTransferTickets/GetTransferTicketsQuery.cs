using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Queries.GetTransferTickets;

public sealed record GetTransferTicketsQuery(
    string? Search,
    string? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 20,
    Guid? MemberPackageId = null) : IRequest<Result<PagedResult<TransferTicketSummaryDto>>>;
