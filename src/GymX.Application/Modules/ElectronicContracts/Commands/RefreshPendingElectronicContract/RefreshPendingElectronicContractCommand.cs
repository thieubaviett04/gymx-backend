using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.RefreshPendingElectronicContract;

public sealed record RefreshPendingElectronicContractCommand(
    string DocumentType,
    Guid ReferenceId) : IRequest<Result<ElectronicContractSummaryDto>>;
