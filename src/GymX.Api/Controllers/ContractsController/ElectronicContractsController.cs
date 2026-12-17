using GymX.Api.Common.Controllers;
using GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;
using GymX.Application.Modules.ElectronicContracts.Queries.DownloadSignedContractPdf;
using GymX.Application.Modules.ElectronicContracts.Queries.GetElectronicContractByReference;
using GymX.Domain.Constants.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.ContractsController;

[Route("api/v1/admin/electronic-contracts")]
[Authorize(Policy = PolicyNames.RequireAdminOrReceptionist)]
public sealed class ElectronicContractsController : ApiControllerBase
{
    [HttpGet("by-package/{memberPackageId:guid}")]
    public async Task<IActionResult> GetByMemberPackage(
        [FromRoute] Guid memberPackageId,
        CancellationToken cancellationToken = default) =>
        HandleResult(await Sender.Send(new GetElectronicContractByReferenceQuery(memberPackageId), cancellationToken));

    [HttpGet("by-reference/{documentType}/{referenceId:guid}")]
    public async Task<IActionResult> GetByReference(
        [FromRoute] string documentType,
        [FromRoute] Guid referenceId,
        CancellationToken cancellationToken = default) =>
        HandleResult(await Sender.Send(
            new GetElectronicContractByReferenceQuery(referenceId, documentType),
            cancellationToken));

    [HttpPost("by-package/{memberPackageId:guid}/resend-link")]
    public async Task<IActionResult> ResendSigningLink(
        [FromRoute] Guid memberPackageId,
        CancellationToken cancellationToken = default) =>
        HandleResult(await Sender.Send(new SendSigningLinkCommand(memberPackageId), cancellationToken));

    [HttpPost("by-reference/{documentType}/{referenceId:guid}/resend-link")]
    public async Task<IActionResult> ResendSigningLinkByReference(
        [FromRoute] string documentType,
        [FromRoute] Guid referenceId,
        [FromQuery] string? signerRole = null,
        CancellationToken cancellationToken = default) =>
        HandleResult(await Sender.Send(
            new SendSigningLinkCommand(referenceId, documentType, signerRole),
            cancellationToken));

    [HttpGet("{id:guid}/pdf")]
    public async Task<IActionResult> DownloadSignedPdf(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new DownloadSignedContractPdfQuery(ContractId: id, SigningToken: null),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return HandleResult(result);
        }

        return File(result.Value.FileBytes, result.Value.ContentType, result.Value.FileName);
    }
}
