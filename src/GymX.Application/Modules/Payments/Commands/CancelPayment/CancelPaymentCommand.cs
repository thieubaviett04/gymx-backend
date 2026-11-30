using GymX.Application.Common.Interfaces;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Payments.Commands.CancelPayment;

public record CancelPaymentCommand(long OrderCode) : IRequest<Result<bool>>;

public class CancelPaymentCommandHandler(
    IPaymentService paymentService,
    ISender sender) : IRequestHandler<CancelPaymentCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(CancelPaymentCommand request, CancellationToken cancellationToken)
    {
        var gatewayCancelResult = await paymentService.CancelPaymentAsync(request.OrderCode, cancellationToken);
        if (!gatewayCancelResult.IsSuccess)
        {
            return Result<bool>.Failure(gatewayCancelResult.Error);
        }

        return await sender.Send(new HandlePaymentWebhookCommand(request.OrderCode, false), cancellationToken);
    }
}

