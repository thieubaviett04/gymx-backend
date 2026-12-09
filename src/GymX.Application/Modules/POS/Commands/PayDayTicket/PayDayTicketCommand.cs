using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.PayDayTicket;

public sealed record PayDayTicketCommand(Guid Id, string PaymentMethod = PaymentMethodType.VietQr)
    : IRequest<Result<DayTicketPaymentResultDto>>;
