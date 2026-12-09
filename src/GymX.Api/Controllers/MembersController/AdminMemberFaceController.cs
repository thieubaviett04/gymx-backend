using GymX.Application.Modules.Members.Commands.RegisterMemberFace;
using GymX.Application.Modules.Members.Queries.GetMemberFaceDetail;
using GymX.Domain.Constants;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.MembersController;

[ApiController]
[Route("api/v1/admin/members/{memberId:guid}/face")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class AdminMemberFaceController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> RegisterFace(
        [FromRoute] Guid memberId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { message = "Vui lòng chọn ảnh khuôn mặt." });
        }

        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream, cancellationToken);
        var imageBytes = memoryStream.ToArray();

        var command = new RegisterMemberFaceCommand(
            memberId,
            imageBytes,
            file.FileName,
            file.ContentType,
            file.Length);

        var result = await mediator.Send(command, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                Domain.Common.Models.ErrorType.NotFound => NotFound(new { error = result.Error, message = result.Error.Description, code = result.Error.Code }),
                Domain.Common.Models.ErrorType.Conflict => Conflict(new { error = result.Error, message = result.Error.Description, code = result.Error.Code }),
                _ => BadRequest(new { error = result.Error, message = result.Error.Description, code = result.Error.Code })
            };
        }

        return Ok(new { success = true, data = result.Value, message = "Đăng ký khuôn mặt hội viên thành công." });
    }

    [HttpGet]
    public async Task<IActionResult> GetFaceDetail(
        [FromRoute] Guid memberId,
        CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new GetMemberFaceDetailQuery(memberId), cancellationToken);
        if (result.IsFailure)
        {
            return result.Error.Type switch
            {
                Domain.Common.Models.ErrorType.NotFound => NotFound(new { error = result.Error, message = result.Error.Description, code = result.Error.Code }),
                _ => BadRequest(new { error = result.Error, message = result.Error.Description, code = result.Error.Code })
            };
        }

        return Ok(new { success = true, data = result.Value });
    }
}
