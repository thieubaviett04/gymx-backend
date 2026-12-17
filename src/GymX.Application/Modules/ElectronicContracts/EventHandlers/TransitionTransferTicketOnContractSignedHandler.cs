using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Events.Contracts;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.EventHandlers;

public sealed class TransitionTransferTicketOnContractSignedHandler(
    IContractTransferRepository contractTransferRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractTicketLifecycleService lifecycleService)
    : INotificationHandler<DomainEventNotification<ElectronicContractSignedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<ElectronicContractSignedDomainEvent> notification,
        CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (!string.Equals(domainEvent.DocumentType, ElectronicContractDocumentType.Transfer, StringComparison.OrdinalIgnoreCase))
            return;

        var transferTicket = await contractTransferRepository.GetByIdAsync(domainEvent.ReferenceId, cancellationToken);
        if (transferTicket is null)
            return;

        if (transferTicket.TotalAmount > 0m)
            transferTicket.MarkSignedAwaitingPayment();
        else if (await memberPackageRepository.GetByIdAsync(transferTicket.SourceMemberPackageId, cancellationToken) is { } sourcePackage)
            await lifecycleService.MaterializeOrActivateTransferTicketAsync(
                transferTicket,
                sourcePackage,
                0m,
                transferTicket.SalesEmployeeId,
                transferTicket.CreatedByName ?? ElectronicContractDefaults.SystemActorName,
                cancellationToken);

        contractTransferRepository.Update(transferTicket);
    }
}
