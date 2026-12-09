using System.Security.Claims;
using GymX.Api.Common.Controllers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Modules.MemberViolations.Commands.CreateMemberViolation;
using GymX.Application.Modules.MemberViolations.Commands.ReviewMemberViolation;
using GymX.Application.Modules.MemberViolations.DTOs.Request;
using GymX.Application.Modules.MemberViolations.Queries.GetMemberViolationById;
using GymX.Application.Modules.MemberViolations.Queries.GetMemberViolations;
using GymX.Application.Modules.PenaltyRules.Queries.GetPenaltyRulesLookup;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.MembersController;

[Route("api/v1/member-violations")]
[Authorize(Roles = $"{RoleCode.Admin},{RoleCode.Receptionist}")]
public class MemberViolationsController : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetMemberViolations(
        [FromQuery] string? search,
        [FromQuery] Guid? memberId,
        [FromQuery] string? status,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetMemberViolationsQuery(search, memberId, status, fromDate, toDate, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetMemberViolationById(
        [FromRoute] Guid id,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMemberViolationByIdQuery(id), cancellationToken));

    [HttpGet("penalty-rules-lookup")]
    public async Task<IActionResult> GetMemberPenaltyRulesLookup(
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetPenaltyRulesLookupQuery(RuleTargetAudience.Member, IncludeGeneral: false),
            cancellationToken));

    [HttpPost]
    public async Task<IActionResult> CreateMemberViolation(
        [FromBody] CreateMemberViolationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var currentUserId))
        {
            return Unauthorized();
        }

        var isAdmin = User.IsInRole(RoleCode.Admin);
        var recordedBy = request.RecordedBy ?? currentUserId;

        var result = await Sender.Send(new CreateMemberViolationCommand(
            request.MemberId,
            request.PenaltyRuleId,
            request.OccurredAt,
            recordedBy,
            request.EvidenceUrl,
            request.Note,
            AutoApprove: isAdmin,
            SuspensionDays: isAdmin ? request.SuspensionDays : null,
            ReviewedBy: isAdmin ? currentUserId : null), cancellationToken);

        return HandleCreatedResult(
            nameof(GetMemberViolationById),
            new { id = result.IsSuccess ? result.Value.Id : Guid.Empty },
            result);
    }

    [HttpPost("upload-evidence")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadEvidence(
        IFormFile file,
        [FromServices] IFileStorageService fileStorageService,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { success = false, error = new { code = "MemberViolation.EvidenceFileEmpty", description = "Vui lòng chọn file bằng chứng để tải lên." } });
        }

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".pdf" };
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension))
        {
            return BadRequest(new { success = false, error = new { code = "MemberViolation.InvalidFileType", description = "Chỉ chấp nhận các tệp định dạng JPG, PNG, WEBP hoặc PDF." } });
        }

        if (file.Length > 10 * 1024 * 1024)
        {
            return BadRequest(new { success = false, error = new { code = "MemberViolation.FileTooLarge", description = "Dung lượng tệp không được vượt quá 10MB." } });
        }

        await using var stream = file.OpenReadStream();
        var evidenceUrl = await fileStorageService.SaveFileAsync(stream, file.FileName, "member-violations", cancellationToken);

        return Ok(new { success = true, data = new { evidenceUrl }, message = "Tải lên tệp bằng chứng thành công." });
    }

    [HttpPatch("{id:guid}/review")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> ReviewMemberViolation(
        [FromRoute] Guid id,
        [FromBody] ReviewMemberViolationRequest request,
        CancellationToken cancellationToken = default)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdStr, out var reviewedBy))
        {
            return Unauthorized();
        }

        return HandleResult(
            await Sender.Send(new ReviewMemberViolationCommand(
                id,
                request.Approve,
                reviewedBy,
                request.AppliedPolicy,
                request.SuspensionDays,
                request.ReviewNote), cancellationToken),
            request.Approve
                ? "Phê duyệt và áp dụng chính sách vi phạm hội viên thành công."
                : "Đã từ chối biên bản vi phạm hội viên.");
    }
}
