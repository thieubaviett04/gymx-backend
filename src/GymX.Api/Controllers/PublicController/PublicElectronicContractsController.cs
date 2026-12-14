using GymX.Api.Common.Controllers;
using GymX.Application.Modules.ElectronicContracts.Commands.RequestContractOtp;
using GymX.Application.Modules.ElectronicContracts.Commands.SignElectronicContract;
using GymX.Application.Modules.ElectronicContracts.Commands.VerifyElectronicContractPdf;
using GymX.Application.Modules.ElectronicContracts.DTOs.Request;
using GymX.Application.Modules.ElectronicContracts.Queries.DownloadSignedContractPdf;
using GymX.Application.Modules.ElectronicContracts.Queries.GetContractForSigningByToken;
using GymX.Application.Modules.ElectronicContracts.Queries.VerifyElectronicContractByCode;
using GymX.Domain.Constants.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PublicController;

[Route("api/v1/public/electronic-contracts")]
[AllowAnonymous]
public sealed class PublicElectronicContractsController : ApiControllerBase
{
    [HttpGet("{token}")]
    public async Task<IActionResult> GetContractForSigning(
        [FromRoute] string token,
        CancellationToken cancellationToken = default) =>
        HandleResult(await Sender.Send(new GetContractForSigningByTokenQuery(token), cancellationToken));

    [HttpPost("{token}/request-otp")]
    public async Task<IActionResult> RequestOtp(
        [FromRoute] string token,
        CancellationToken cancellationToken = default) =>
        HandleResult(await Sender.Send(new RequestContractOtpCommand(token), cancellationToken));

    [HttpPost("{token}/sign")]
    public async Task<IActionResult> SignContract(
        [FromRoute] string token,
        [FromBody] SignElectronicContractRequest request,
        CancellationToken cancellationToken = default)
    {
        var signerIp = ResolveClientIpAddress();
        var userAgent = Request.Headers.UserAgent.ToString();

        var result = await Sender.Send(
            new SignElectronicContractCommand(
                SigningToken: token,
                OtpCode: request.OtpCode,
                SignatureImageBase64: request.SignatureImageBase64,
                AcceptedTerms: request.AcceptedTerms,
                SignerIpAddress: signerIp,
                SignerUserAgent: userAgent),
            cancellationToken);

        return HandleResult(result);
    }

    [HttpGet("{token}/pdf")]
    public async Task<IActionResult> DownloadSignedPdfByToken(
        [FromRoute] string token,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new DownloadSignedContractPdfQuery(ContractId: null, SigningToken: token),
            cancellationToken);

        if (!result.IsSuccess)
        {
            return HandleResult(result);
        }

        return File(result.Value.FileBytes, result.Value.ContentType, result.Value.FileName);
    }

    [HttpGet("verify/{contractNumber}")]
    public async Task<IActionResult> VerifyByCode(
        [FromRoute] string contractNumber,
        CancellationToken cancellationToken = default) =>
        HandleResult(await Sender.Send(new VerifyElectronicContractByCodeQuery(contractNumber), cancellationToken));

    [HttpPost("verify-pdf")]
    [RequestSizeLimit(ElectronicContractDefaults.MaxVerifyPdfBytes + 1024 * 1024)]
    public async Task<IActionResult> VerifyUploadedPdf(
        IFormFile? file,
        CancellationToken cancellationToken = default)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new
            {
                success = false,
                error = new
                {
                    code = "ElectronicContract.InvalidPdfFile",
                    description = "Vui lòng chọn tệp PDF hợp đồng cần kiểm tra."
                }
            });
        }

        using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream, cancellationToken);
        var pdfBytes = memoryStream.ToArray();

        return HandleResult(await Sender.Send(new VerifyElectronicContractPdfCommand(pdfBytes), cancellationToken));
    }

    private string ResolveClientIpAddress()
    {
        var forwardedFor = Request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            var firstIp = forwardedFor.Split(',')[0].Trim();
            if (!string.IsNullOrWhiteSpace(firstIp))
            {
                return firstIp;
            }
        }

        return HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
