using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.GetElectronicContractByReference;

public sealed class GetElectronicContractByReferenceQueryHandler(
    IElectronicContractWorkflowService workflowService)
    : IRequestHandler<GetElectronicContractByReferenceQuery, Result<ElectronicContractSummaryDto?>>
{
    public Task<Result<ElectronicContractSummaryDto?>> Handle(
        GetElectronicContractByReferenceQuery request,
        CancellationToken cancellationToken) =>
        workflowService.GetByMemberPackageIdAsync(request.MemberPackageId, cancellationToken);
}
