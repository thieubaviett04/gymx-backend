using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;

public sealed record SendSigningLinkCommand(Guid MemberPackageId)
    : IRequest<Result<ElectronicContractSummaryDto>>;
