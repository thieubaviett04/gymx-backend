using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;

public sealed record SendSigningLinkCommand(
    Guid ReferenceId,
    string DocumentType = ElectronicContractDocumentType.Registration,
    string? SignerRole = null,
    bool EnforceCooldown = true)
    : IRequest<Result<ElectronicContractSummaryDto>>;
