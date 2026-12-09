using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.PayContractTicket;

public sealed record PayContractTicketCommand(
    string TicketType,
    Guid TicketId,
    string PaymentMethod = PaymentMethodType.Cash,
    decimal? PaidAmount = null) : IRequest<Result<TicketPaymentResultDto>>;
