namespace GymX.Application.Modules.ContractRenewals.DTOs.Request;

public sealed record UpdateRenewalTicketRequest(
    int AddedMonths,
    int AddedDays,
    int AddedSessions,
    DateOnly ExtensionDate,
    DateOnly NewEndDate,
    string? Note);
