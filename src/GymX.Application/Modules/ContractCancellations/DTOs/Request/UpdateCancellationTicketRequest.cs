namespace GymX.Application.Modules.ContractCancellations.DTOs.Request;

public sealed record UpdateCancellationTicketRequest(
    decimal CancelFee,
    decimal RefundAmount,
    DateOnly? RefundDate,
    string? Reason,
    string? Note);
