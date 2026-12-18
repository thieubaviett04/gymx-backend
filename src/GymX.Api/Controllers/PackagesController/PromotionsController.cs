using GymX.Application.Modules.Promotions.Commands.CreatePromotion;
using GymX.Application.Modules.Promotions.Commands.DeletePromotion;
using GymX.Application.Modules.Promotions.DTOs;
using GymX.Application.Modules.Promotions.Queries.GetPromotions;
using GymX.Domain.Constants.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PackagesController;

[ApiController]
[Route("api/v1/admin/promotions")]
[Authorize(Policy = PolicyNames.RequireAdminOrReceptionist)]
public sealed class PromotionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetPromotions(CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new GetPromotionsQuery(), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return BadRequest(new { error = result.Error });
    }

    [HttpPost]
    public async Task<IActionResult> CreatePromotion(
        [FromBody] CreatePromotionRequest request,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(
            new CreatePromotionCommand(request.Name, request.DiscountType, request.DiscountValue),
            cancellationToken);

        if (result.IsSuccess)
        {
            return Ok(new { success = true, data = result.Value });
        }

        return result.Error.Code switch
        {
            "Promotion.NameAlreadyExists" => Conflict(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> DeletePromotion(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
    {
        var result = await sender.Send(new DeletePromotionCommand(id), cancellationToken);
        if (result.IsSuccess)
        {
            return Ok(new { success = true });
        }

        return result.Error.Code switch
        {
            "Promotion.NotFound" => NotFound(new { error = result.Error }),
            _ => BadRequest(new { error = result.Error })
        };
    }
}
