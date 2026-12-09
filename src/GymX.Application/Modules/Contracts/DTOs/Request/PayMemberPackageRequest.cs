namespace GymX.Application.Modules.Contracts.DTOs.Request;

public sealed record PayMemberPackageRequest(decimal Amount, string? PaymentMethod, string? Note);
