using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.ContractTickets;

public record GetRenewalTicketsQuery(
    string? Search,
    string? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<RenewalTicketSummaryDto>>;

public class GetRenewalTicketsQueryHandler(IMemberPackageRepository repository)
    : IRequestHandler<GetRenewalTicketsQuery, PagedResult<RenewalTicketSummaryDto>>
{
    public Task<PagedResult<RenewalTicketSummaryDto>> Handle(GetRenewalTicketsQuery request, CancellationToken cancellationToken)
        => repository.GetRenewalTicketsPagedAsync(request.Search, request.Status, request.FromDate, request.ToDate, request.Page, request.PageSize, cancellationToken);
}

public record GetRenewalTicketDetailQuery(Guid TicketId) : IRequest<RenewalTicketDetailDto?>;

public class GetRenewalTicketDetailQueryHandler(IMemberPackageRepository repository)
    : IRequestHandler<GetRenewalTicketDetailQuery, RenewalTicketDetailDto?>
{
    public Task<RenewalTicketDetailDto?> Handle(GetRenewalTicketDetailQuery request, CancellationToken cancellationToken)
        => repository.GetRenewalTicketDetailAsync(request.TicketId, cancellationToken);
}

public record GetFreezeTicketsQuery(
    string? Search,
    string? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<FreezeTicketSummaryDto>>;

public class GetFreezeTicketsQueryHandler(IMemberPackageRepository repository)
    : IRequestHandler<GetFreezeTicketsQuery, PagedResult<FreezeTicketSummaryDto>>
{
    public Task<PagedResult<FreezeTicketSummaryDto>> Handle(GetFreezeTicketsQuery request, CancellationToken cancellationToken)
        => repository.GetFreezeTicketsPagedAsync(request.Search, request.Status, request.FromDate, request.ToDate, request.Page, request.PageSize, cancellationToken);
}

public record GetFreezeTicketDetailQuery(Guid TicketId) : IRequest<FreezeTicketDetailDto?>;

public class GetFreezeTicketDetailQueryHandler(IMemberPackageRepository repository)
    : IRequestHandler<GetFreezeTicketDetailQuery, FreezeTicketDetailDto?>
{
    public Task<FreezeTicketDetailDto?> Handle(GetFreezeTicketDetailQuery request, CancellationToken cancellationToken)
        => repository.GetFreezeTicketDetailAsync(request.TicketId, cancellationToken);
}

public record GetTransferTicketsQuery(
    string? Search,
    string? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 20,
    Guid? MemberPackageId = null) : IRequest<PagedResult<TransferTicketSummaryDto>>;

public class GetTransferTicketsQueryHandler(IMemberPackageRepository repository)
    : IRequestHandler<GetTransferTicketsQuery, PagedResult<TransferTicketSummaryDto>>
{
    public Task<PagedResult<TransferTicketSummaryDto>> Handle(GetTransferTicketsQuery request, CancellationToken cancellationToken)
        => repository.GetTransferTicketsPagedAsync(request.Search, request.Status, request.FromDate, request.ToDate, request.Page, request.PageSize, request.MemberPackageId, cancellationToken);
}

public record GetTransferTicketDetailQuery(Guid TicketId) : IRequest<TransferTicketDetailDto?>;

public class GetTransferTicketDetailQueryHandler(IMemberPackageRepository repository)
    : IRequestHandler<GetTransferTicketDetailQuery, TransferTicketDetailDto?>
{
    public Task<TransferTicketDetailDto?> Handle(GetTransferTicketDetailQuery request, CancellationToken cancellationToken)
        => repository.GetTransferTicketDetailAsync(request.TicketId, cancellationToken);
}

public record GetCancellationTicketsQuery(
    string? Search,
    string? Status,
    DateOnly? FromDate,
    DateOnly? ToDate,
    int Page = 1,
    int PageSize = 20) : IRequest<PagedResult<CancellationTicketSummaryDto>>;

public class GetCancellationTicketsQueryHandler(IMemberPackageRepository repository)
    : IRequestHandler<GetCancellationTicketsQuery, PagedResult<CancellationTicketSummaryDto>>
{
    public Task<PagedResult<CancellationTicketSummaryDto>> Handle(GetCancellationTicketsQuery request, CancellationToken cancellationToken)
        => repository.GetCancellationTicketsPagedAsync(request.Search, request.Status, request.FromDate, request.ToDate, request.Page, request.PageSize, cancellationToken);
}

public record GetCancellationTicketDetailQuery(Guid TicketId) : IRequest<CancellationTicketDetailDto?>;

public class GetCancellationTicketDetailQueryHandler(IMemberPackageRepository repository)
    : IRequestHandler<GetCancellationTicketDetailQuery, CancellationTicketDetailDto?>
{
    public Task<CancellationTicketDetailDto?> Handle(GetCancellationTicketDetailQuery request, CancellationToken cancellationToken)
        => repository.GetCancellationTicketDetailAsync(request.TicketId, cancellationToken);
}
