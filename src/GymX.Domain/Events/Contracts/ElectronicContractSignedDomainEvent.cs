using GymX.Domain.Contracts;

namespace GymX.Domain.Events.Contracts;

public sealed record ElectronicContractSignedDomainEvent(
    string DocumentType,
    Guid ReferenceId,
    DateOnly SignedDateVietnam,
    DateTime OccurredOn) : IDomainEvent;
