using GymX.Application.Common.Interfaces;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Payments.Commands.ProcessWebhookPayload;

public record ProcessPaymentWebhookCommand(string RawPayload) : IRequest<Result<bool>>;

public class ProcessPaymentWebhookCommandHandler(
    IPaymentService paymentService,
    ISender sender) : IRequestHandler<ProcessPaymentWebhookCommand, Result<bool>>
{
    private const long PayOSTestOrderCode = 123;

    public async Task<Result<bool>> Handle(ProcessPaymentWebhookCommand request, CancellationToken cancellationToken)
    {
        var verificationResult = await paymentService.VerifyWebhookAsync(request.RawPayload, cancellationToken);
        if (!verificationResult.IsSuccess)
        {
            return Result<bool>.Failure(verificationResult.Error);
        }

        var handleResult = await sender.Send(
            new HandlePaymentWebhookCommand(
                verificationResult.Value.OrderCode,
                verificationResult.Value.Success),
            cancellationToken);

        if (!handleResult.IsSuccess
            && handleResult.Error.Code == "Invoice.NotFound"
            && verificationResult.Value.OrderCode == PayOSTestOrderCode)
        {
            return Result<bool>.Success(true);
        }

        return handleResult;
    }
}

