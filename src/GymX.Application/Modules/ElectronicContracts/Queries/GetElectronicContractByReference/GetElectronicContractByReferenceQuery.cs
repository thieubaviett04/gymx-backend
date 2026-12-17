using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.GetElectronicContractByReference;

public sealed record GetElectronicContractByReferenceQuery(
    Guid ReferenceId,
    string DocumentType = ElectronicContractDocumentType.Registration)
    : IRequest<Result<ElectronicContractSummaryDto?>>;
