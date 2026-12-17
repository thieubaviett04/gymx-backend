using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Models;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Events.Contracts;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.EventHandlers;

public sealed class MarkMemberPackageSignedOnContractSignedHandler(
    IMemberPackageRepository memberPackageRepository)
    : INotificationHandler<DomainEventNotification<ElectronicContractSignedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<ElectronicContractSignedDomainEvent> notification,
        CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (!string.Equals(domainEvent.DocumentType, ElectronicContractDocumentType.Registration, StringComparison.OrdinalIgnoreCase))
            return;

        var memberPackage = await memberPackageRepository.GetByIdAsync(domainEvent.ReferenceId, cancellationToken);
        if (memberPackage is null)
            return;

        memberPackage.MarkSignedAwaitingPayment(domainEvent.SignedDateVietnam);
        memberPackageRepository.Update(memberPackage);
    }
}
