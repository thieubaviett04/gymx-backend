using System.Runtime.CompilerServices;
using GymX.Application.Common.Interfaces.Ai;
using GymX.Application.Modules.AiConsultation.Commands.SendAiChat;
using GymX.Application.Modules.AiConsultation.Commands.StreamAiChat;
using GymX.Application.Modules.AiConsultation.DTOs.Request;
using GymX.Application.Modules.AiConsultation.DTOs.Response;
using GymX.Domain.Common.Models;

namespace GymX.Application.Tests.Modules.AiConsultation;

public class AiConsultationHandlerTests
{
    [Fact]
    public async Task SendAiChatCommandHandler_ShouldDelegateToOrchestrator()
    {
        var orchestrator = new FakeOrchestrator();
        var handler = new SendAiChatCommandHandler(orchestrator);

        var result = await handler.Handle(
            new SendAiChatCommand("s-1", "Bảng giá gói tập?", [], "127.0.0.1"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("s-1", result.Value.SessionId);
        Assert.Equal("ok-send", result.Value.Reply);
    }

    [Fact]
    public async Task StreamAiChatCommandHandler_ShouldDelegateStreamToOrchestrator()
    {
        var orchestrator = new FakeOrchestrator();
        var handler = new StreamAiChatCommandHandler(orchestrator);
        var chunks = new List<AiChatStreamChunkDto>();

        await foreach (var chunk in handler.Handle(
            new StreamAiChatCommand("s-2", "HLV nào có chứng chỉ?", [], "127.0.0.1"),
            CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        Assert.Equal(2, chunks.Count);
        Assert.Equal("status", chunks[0].Type);
        Assert.Equal("delta", chunks[1].Type);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validators_ShouldRejectEmptyMessages(string message)
    {
        var sendValidator = new SendAiChatCommandValidator();
        var streamValidator = new StreamAiChatCommandValidator();

        Assert.False(sendValidator.Validate(new SendAiChatCommand("s-1", message, [], "127.0.0.1")).IsValid);
        Assert.False(streamValidator.Validate(new StreamAiChatCommand("s-1", message, [], "127.0.0.1")).IsValid);
    }

    private sealed class FakeOrchestrator : IAiConsultationOrchestrator
    {
        public Task<Result<AiChatResponseDto>> SendAsync(
            string sessionId,
            string message,
            IReadOnlyList<AiChatHistoryItemPayload> history,
            string clientIp,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result.Success(new AiChatResponseDto
            {
                SessionId = sessionId,
                Reply = "ok-send"
            }));

        public async IAsyncEnumerable<AiChatStreamChunkDto> StreamAsync(
            string sessionId,
            string message,
            IReadOnlyList<AiChatHistoryItemPayload> history,
            string clientIp,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return new AiChatStreamChunkDto { Type = "status", Message = "working" };
            yield return new AiChatStreamChunkDto { Type = "delta", Delta = "ok-stream" };
        }
    }
}
