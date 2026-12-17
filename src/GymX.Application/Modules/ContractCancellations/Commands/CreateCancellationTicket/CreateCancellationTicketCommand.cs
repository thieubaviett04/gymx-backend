using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.CreateCancellationTicket;

public sealed record CreateCancellationTicketCommand(
    Guid MemberId,
    Guid PackageId,
    DateOnly? CancelDate = null,
    decimal CancelFee = 0m,
    decimal RefundAmount = 0m,
    DateOnly? RefundDate = null,
    string? RefundPaymentMethod = null,
    string? TicketCode = null,
    string? Reason = null,
    string? Note = null,
    Guid? SalesEmployeeId = null,
    string? PaymentMethod = null,
    decimal? PaidAmount = null) : IRequest<Result<CancellationTicketDetailDto>>;
