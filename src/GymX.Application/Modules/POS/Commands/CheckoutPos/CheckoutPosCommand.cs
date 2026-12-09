using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.CheckoutPos;

public record CheckoutPosCommand(
    List<PosCheckoutItemRequest>? Items,
    string CustomerType,
    Guid? MemberId,
    string? GuestName,
    string? GuestPhone,
    string? TicketTypeCode,
    DateOnly? TicketDate,
    int Quantity,
    bool IsGrouped,
    bool ApplyVat,
    decimal VatPercent,
    bool PriceIncludesVat,
    string PaymentMethod,
    string? Note,
    Guid? SalesEmployeeId = null) : IRequest<Result<PosCheckoutResponse>>;
