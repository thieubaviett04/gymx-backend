namespace GymX.Application.Modules.Contracts.DTOs.Request;

public sealed record ActivatePackageRequest(DateOnly? ActivationDate = null);
