using GymX.Domain.Contracts;
using MediatR;

namespace GymX.Application.Common.Models;

public sealed record DomainEventNotification<TDomainEvent>(TDomainEvent DomainEvent)
    : INotification
    where TDomainEvent : IDomainEvent;
