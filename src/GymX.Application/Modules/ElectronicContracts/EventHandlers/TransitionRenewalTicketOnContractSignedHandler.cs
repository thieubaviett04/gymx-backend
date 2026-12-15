using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Events.Contracts;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.EventHandlers;

public sealed class TransitionRenewalTicketOnContractSignedHandler(
    IContractRenewalRepository contractRenewalRepository,
    IMemberPackageRepository memberPackageRepository,
    IContractTicketLifecycleService lifecycleService)
    : INotificationHandler<DomainEventNotification<ElectronicContractSignedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<ElectronicContractSignedDomainEvent> notification,
        CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (!string.Equals(domainEvent.DocumentType, ElectronicContractDocumentType.Renewal, StringComparison.OrdinalIgnoreCase))
            return;

        var renewalTicket = await contractRenewalRepository.GetByIdAsync(domainEvent.ReferenceId, cancellationToken);
        if (renewalTicket is null)
            return;

        if (renewalTicket.TotalAmount > 0m)
            renewalTicket.MarkSignedAwaitingPayment();
        else if (await memberPackageRepository.GetByIdAsync(renewalTicket.MemberPackageId, cancellationToken) is { } targetPackage)
            lifecycleService.ActivateRenewalTicket(renewalTicket, targetPackage, 0m, null);

        contractRenewalRepository.Update(renewalTicket);
    }
}
