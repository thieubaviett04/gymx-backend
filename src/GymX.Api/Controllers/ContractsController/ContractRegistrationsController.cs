using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Contracts.Commands.ActivateMemberPackage;
using GymX.Application.Modules.Contracts.Commands.PayMemberPackage;
using GymX.Application.Modules.Contracts.Commands.RegisterMemberPackage;
using GymX.Application.Modules.Contracts.Commands.UpdateMemberPackage;
using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Application.Modules.Contracts.Queries.GetAdminMemberPackageDetail;
using GymX.Application.Modules.Contracts.Queries.GetAdminMemberPackages;
using GymX.Application.Modules.Contracts.Queries.GetMemberPackages;
using GymX.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.ContractsController;

[Route("api/v1/admin")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class ContractRegistrationsController : ApiControllerBase
{
    [HttpGet("member-packages")]
    public async Task<IActionResult> GetAllMemberPackages(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int? expiringInDays,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetAdminMemberPackagesQuery(search, status, expiringInDays, page, pageSize),
            cancellationToken));

    [HttpGet("member-packages/{id:guid}")]
    public async Task<IActionResult> GetMemberPackageDetail(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetAdminMemberPackageDetailQuery(id), cancellationToken));

    [HttpGet("members/{id:guid}/packages")]
    public async Task<IActionResult> GetMemberPackages(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMemberPackagesQuery(id), cancellationToken));

    [HttpPost("members/{id:guid}/packages/register")]
    public async Task<IActionResult> RegisterPackage(
        [FromRoute] Guid id,
        [FromBody] RegisterMemberPackageRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(RegisterMemberPackageCommand.FromRequest(id, request), cancellationToken));

    [HttpPut("members/{id:guid}/packages/{packageId:guid}")]
    public async Task<IActionResult> UpdatePackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] UpdateMemberPackageRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(UpdateMemberPackageCommand.FromRequest(id, packageId, request), cancellationToken));

    [HttpPatch("members/{id:guid}/packages/{packageId:guid}/activate")]
    public async Task<IActionResult> ActivatePackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] ActivatePackageRequest? request = null,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new ActivateMemberPackageCommand(id, packageId, request?.ActivationDate), cancellationToken));

    [HttpPost("members/{id:guid}/packages/{packageId:guid}/pay")]
    public async Task<IActionResult> PayMemberPackage(
        [FromRoute] Guid id,
        [FromRoute] Guid packageId,
        [FromBody] PayMemberPackageRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new PayMemberPackageCommand(id, packageId, request.Amount, request.PaymentMethod ?? "CASH", request.Note),
            cancellationToken));
}
