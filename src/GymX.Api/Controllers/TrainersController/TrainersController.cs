using GymX.Api.Common.Controllers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Modules.Trainers.Commands.CompletePtSession;
using GymX.Application.Modules.Trainers.Commands.CreateTrainerDocument;
using GymX.Application.Modules.Trainers.Commands.DeleteTrainerDocument;
using GymX.Application.Modules.Trainers.Commands.ReviewTrainerDocument;
using GymX.Application.Modules.Trainers.Commands.UpdateMyTrainerProfile;
using GymX.Application.Modules.Trainers.DTOs.Request;
using GymX.Application.Modules.Trainers.Queries.GetMyTrainerClientDetail;
using GymX.Application.Modules.Trainers.Queries.GetMyTrainerClients;
using GymX.Application.Modules.Trainers.Queries.GetMyTrainerOverview;
using GymX.Application.Modules.Trainers.Queries.GetMyTrainerProfile;
using GymX.Application.Modules.Trainers.Queries.GetTrainerDocumentDetail;
using GymX.Application.Modules.Trainers.Queries.GetTrainerDocuments;
using GymX.Application.Modules.Trainers.Queries.GetTrainers;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.TrainersController;

[Route("api/v1/trainers")]
[Authorize]
public class TrainersController : ApiControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> GetTrainers([FromQuery] string? search, CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetTrainersQuery(search), cancellationToken));

    [HttpGet("me")]
    public async Task<IActionResult> GetMyTrainerProfile(CancellationToken cancellationToken)
        => HandleResult(await Sender.Send(new GetMyTrainerProfileQuery(), cancellationToken));

    [HttpPatch("me")]
    public async Task<IActionResult> UpdateMyTrainerProfile(
        [FromBody] UpdateMyTrainerProfileRequest request,
        CancellationToken cancellationToken)
        => HandleResult(
            await Sender.Send(UpdateMyTrainerProfileCommand.FromRequest(request), cancellationToken),
            "Cập nhật hồ sơ huấn luyện viên thành công.");

    [HttpGet("me/overview")]
    [Authorize(Roles = RoleCode.Trainer)]
    public async Task<IActionResult> GetMyOverview(CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMyTrainerOverviewQuery(), cancellationToken));

    [HttpGet("me/clients")]
    [Authorize(Roles = RoleCode.Trainer)]
    public async Task<IActionResult> GetMyClients(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetMyTrainerClientsQuery(search, status, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("me/clients/{memberPackageId:guid}")]
    [Authorize(Roles = RoleCode.Trainer)]
    public async Task<IActionResult> GetMyClientDetail(
        [FromRoute] Guid memberPackageId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetMyTrainerClientDetailQuery(memberPackageId), cancellationToken));

    [HttpPost("me/clients/{memberPackageId:guid}/complete-session")]
    [Authorize(Roles = RoleCode.Trainer)]
    public async Task<IActionResult> CompletePtSession(
        [FromRoute] Guid memberPackageId,
        [FromBody] CompletePtSessionRequest? request,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(
                new CompletePtSessionCommand(memberPackageId, request?.SessionDate, request?.Notes),
                cancellationToken),
            "Xác nhận hoàn thành buổi tập thành công.");

    [HttpPost("upload-document")]
    [Authorize(Roles = $"{RoleCode.Trainer},{RoleCode.Admin}")]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> UploadDocumentFile(
        IFormFile file,
        [FromServices] IFileStorageService fileStorageService,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new
            {
                success = false,
                error = new { code = "Trainer.DocumentFileEmpty", description = "Vui lòng chọn tệp chứng chỉ để tải lên." }
            });
        }

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".pdf" };
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension))
        {
            return BadRequest(new
            {
                success = false,
                error = new { code = "Trainer.InvalidDocumentFileType", description = "Chỉ chấp nhận các tệp định dạng JPG, PNG, WEBP hoặc PDF." }
            });
        }

        if (file.Length > 10 * 1024 * 1024)
        {
            return BadRequest(new
            {
                success = false,
                error = new { code = "Trainer.DocumentFileTooLarge", description = "Dung lượng tệp chứng chỉ không được vượt quá 10MB." }
            });
        }

        await using var stream = file.OpenReadStream();
        var fileUrl = await fileStorageService.SaveFileAsync(stream, file.FileName, "trainer-documents", cancellationToken);

        return Ok(new { success = true, data = new { fileUrl } });
    }

    [HttpGet("me/documents")]
    [Authorize(Roles = RoleCode.Trainer)]
    public async Task<IActionResult> GetMyDocuments(
        [FromQuery] string? search,
        [FromQuery] string? documentType,
        [FromQuery] string? status,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetTrainerDocumentsQuery(false, null, search, documentType, status, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("me/documents/{documentId:guid}")]
    [Authorize(Roles = RoleCode.Trainer)]
    public async Task<IActionResult> GetMyDocumentDetail(
        [FromRoute] Guid documentId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetTrainerDocumentDetailQuery(documentId, false), cancellationToken));

    [HttpPost("me/documents")]
    [Authorize(Roles = RoleCode.Trainer)]
    public async Task<IActionResult> CreateMyDocument(
        [FromBody] CreateMyTrainerDocumentRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(
                new CreateTrainerDocumentCommand(
                    null,
                    false,
                    request.DocumentType,
                    request.DocumentName,
                    request.IssuingOrganization,
                    request.DocumentNumber,
                    request.IssuedDate,
                    request.ExpiryDate,
                    request.FileUrl),
                cancellationToken),
            "Gửi hồ sơ chứng chỉ thành công.");

    [HttpDelete("me/documents/{documentId:guid}")]
    [Authorize(Roles = RoleCode.Trainer)]
    public async Task<IActionResult> DeleteMyDocument(
        [FromRoute] Guid documentId,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new DeleteTrainerDocumentCommand(documentId, false), cancellationToken),
            "Xóa chứng chỉ thành công.");

    [HttpGet("documents")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> GetAdminDocuments(
        [FromQuery] Guid? trainerId,
        [FromQuery] string? search,
        [FromQuery] string? documentType,
        [FromQuery] string? status,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(
            new GetTrainerDocumentsQuery(true, trainerId, search, documentType, status, pageIndex, pageSize),
            cancellationToken));

    [HttpGet("documents/{documentId:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> GetAdminDocumentDetail(
        [FromRoute] Guid documentId,
        CancellationToken cancellationToken = default)
        => HandleResult(await Sender.Send(new GetTrainerDocumentDetailQuery(documentId, true), cancellationToken));

    [HttpPost("documents")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> CreateAdminDocument(
        [FromBody] CreateAdminTrainerDocumentRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(
                new CreateTrainerDocumentCommand(
                    request.TrainerId,
                    true,
                    request.DocumentType,
                    request.DocumentName,
                    request.IssuingOrganization,
                    request.DocumentNumber,
                    request.IssuedDate,
                    request.ExpiryDate,
                    request.FileUrl),
                cancellationToken),
            "Thêm chứng chỉ huấn luyện viên thành công.");

    [HttpPatch("documents/{documentId:guid}/review")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> ReviewDocument(
        [FromRoute] Guid documentId,
        [FromBody] ReviewTrainerDocumentRequest request,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new ReviewTrainerDocumentCommand(documentId, request.Approve, request.RejectionReason), cancellationToken),
            request.Approve ? "Phê duyệt chứng chỉ thành công." : "Đã từ chối chứng chỉ.");

    [HttpDelete("documents/{documentId:guid}")]
    [Authorize(Policy = PolicyNames.RequireAdmin)]
    public async Task<IActionResult> DeleteAdminDocument(
        [FromRoute] Guid documentId,
        CancellationToken cancellationToken = default)
        => HandleResult(
            await Sender.Send(new DeleteTrainerDocumentCommand(documentId, true), cancellationToken),
            "Xóa chứng chỉ thành công.");
}
