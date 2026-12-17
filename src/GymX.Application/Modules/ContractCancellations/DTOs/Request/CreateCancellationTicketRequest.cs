namespace GymX.Application.Modules.ContractCancellations.DTOs.Request;

public sealed record CreateCancellationTicketRequest(
    DateOnly? CancelDate,
    decimal CancelFee,
    decimal RefundAmount,
    DateOnly? RefundDate,
    string? RefundPaymentMethod,
    string? TicketCode,
    string? Reason,
    string? Note,
    Guid? SalesEmployeeId = null,
    string? PaymentMethod = null,
    decimal? PaidAmount = null);
