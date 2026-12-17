using GymX.Application.Modules.ContractCancellations.Commands.PayCancellationTicket;
using GymX.Application.Modules.ContractFreezes.Commands.PayFreezeTicket;
using GymX.Application.Modules.ContractRenewals.Commands.PayRenewalTicket;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ContractTransfers.Commands.PayTransferTicket;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.PayContractTicket;

public sealed class PayContractTicketCommandHandler(ISender sender)
    : IRequestHandler<PayContractTicketCommand, Result<TicketPaymentResultDto>>
{
    public Task<Result<TicketPaymentResultDto>> Handle(
        PayContractTicketCommand command,
        CancellationToken cancellationToken)
    {
        var normalizedType = command.TicketType.Trim().ToUpperInvariant();
        return normalizedType switch
        {
            ContractTicketTypes.Renewal => sender.Send(
                new PayRenewalTicketCommand(command.TicketId, command.PaymentMethod, command.PaidAmount),
                cancellationToken),
            ContractTicketTypes.Freeze => sender.Send(
                new PayFreezeTicketCommand(command.TicketId, command.PaymentMethod, command.PaidAmount),
                cancellationToken),
            ContractTicketTypes.Transfer => sender.Send(
                new PayTransferTicketCommand(command.TicketId, command.PaymentMethod, command.PaidAmount),
                cancellationToken),
            ContractTicketTypes.Cancellation => sender.Send(
                new PayCancellationTicketCommand(command.TicketId, command.PaymentMethod, command.PaidAmount),
                cancellationToken),
            _ => Task.FromResult(Result.Failure<TicketPaymentResultDto>(ContractTicketErrors.InvalidType))
        };
    }
}
