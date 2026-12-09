namespace GymX.Application.Modules.Contracts.DTOs.Request;

public sealed record PayContractTicketRequest(string? PaymentMethod, decimal? PaidAmount);
