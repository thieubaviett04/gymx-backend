using System.Text.Json;
using System.Text.Json.Serialization;
using GymX.Api.Common.Controllers;
using GymX.Application.Modules.AiConsultation.Commands.SendAiChat;
using GymX.Application.Modules.AiConsultation.Commands.StreamAiChat;
using GymX.Application.Modules.AiConsultation.DTOs.Request;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace GymX.Api.Controllers.PublicController;

public sealed class AiChatController : ApiControllerBase
{
    private static readonly JsonSerializerOptions StreamJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    [HttpPost("/api/v1/public/ai-chat")]
    [AllowAnonymous]
    public async Task<IActionResult> SendMessage(
        [FromBody] AiChatRequestPayload payload,
        CancellationToken cancellationToken = default)
    {
        var result = await Sender.Send(
            new SendAiChatCommand(
                payload.SessionId ?? string.Empty,
                payload.Message ?? string.Empty,
                payload.History ?? [],
                ResolveClientIp()),
            cancellationToken);

        return HandleResult(result);
    }

    [HttpPost("/api/v1/public/ai-chat/stream")]
    [AllowAnonymous]
    public async Task StreamMessage(
        [FromBody] AiChatRequestPayload payload,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(payload.Message) || payload.Message.Trim().Length > 500)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            await Response.WriteAsJsonAsync(new
            {
                success = false,
                message = "Nội dung câu hỏi phải từ 1 đến 500 ký tự."
            }, cancellationToken);
            return;
        }

        HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
        Response.StatusCode = StatusCodes.Status200OK;
        Response.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";

        var command = new StreamAiChatCommand(
            payload.SessionId ?? string.Empty,
            payload.Message,
            payload.History ?? [],
            ResolveClientIp());

        await foreach (var chunk in Sender.CreateStream(command, cancellationToken))
        {
            var serialized = JsonSerializer.Serialize(chunk, StreamJsonOptions);
            await Response.WriteAsync($"data: {serialized}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);
        }
    }

    private string ResolveClientIp()
    {
        var forwardedFor = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault();
        return !string.IsNullOrWhiteSpace(forwardedFor)
            ? forwardedFor.Split(',')[0].Trim()
            : HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
