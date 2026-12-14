using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.GetElectronicContractByReference;

public sealed record GetElectronicContractByReferenceQuery(Guid MemberPackageId)
    : IRequest<Result<ElectronicContractSummaryDto?>>;
