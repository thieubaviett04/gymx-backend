using GymX.Api.Common.Controllers;
using GymX.Application.Modules.Members.Commands.UpdateMyMemberProfile;
using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.Queries.GetMyMemberProfile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.MembersController;

[Route("api/v1/members")]
[Authorize]
public class MembersController : ApiControllerBase
{
    [HttpGet("me")]
    public async Task<IActionResult> GetMyMemberProfile(CancellationToken cancellationToken)
        => HandleResult(await Sender.Send(new GetMyMemberProfileQuery(), cancellationToken));

    [HttpPatch("me")]
    public async Task<IActionResult> UpdateMyMemberProfile(
        [FromBody] UpdateMyMemberProfileRequest request,
        CancellationToken cancellationToken)
        => HandleResult(
            await Sender.Send(UpdateMyMemberProfileCommand.FromRequest(request), cancellationToken),
            "Cập nhật hồ sơ hội viên thành công.");
}
