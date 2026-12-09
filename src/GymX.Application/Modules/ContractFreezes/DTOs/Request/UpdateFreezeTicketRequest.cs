namespace GymX.Application.Modules.ContractFreezes.DTOs.Request;

public sealed record UpdateFreezeTicketRequest(
    DateOnly FreezeStartDate,
    DateOnly ResumeDate,
    int FreezeMonths,
    int FreezeDays,
    string? Reason,
    string? Note);
