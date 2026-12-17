using GymX.Api.Hubs;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using Microsoft.AspNetCore.SignalR;

namespace GymX.Api.Services;

public sealed class SignalRContractRealtimeNotifier(IHubContext<PaymentHub> hubContext)
    : IContractRealtimeNotifier
{
    public async Task NotifyContractSigningRequestedAsync(
        ContractSigningDisplayPayload payload,
        CancellationToken cancellationToken = default)
    {
        await hubContext.Clients
            .Groups([PaymentHub.CustomerDisplayGroup, $"contract-{payload.MemberPackageId}"])
            .SendAsync("ContractSigningRequested", payload, cancellationToken);
    }

    public async Task NotifyContractPartiallySignedAsync(
        ContractSignedRealtimePayload payload,
        CancellationToken cancellationToken = default)
    {
        await hubContext.Clients
            .Groups([
                $"contract-{payload.MemberPackageId}",
                PaymentHub.AdminPaymentsGroup,
                PaymentHub.CustomerDisplayGroup
            ])
            .SendAsync("ContractPartiallySigned", payload, cancellationToken);
    }

    public async Task NotifyContractSignedAsync(
        ContractSignedRealtimePayload payload,
        CancellationToken cancellationToken = default)
    {
        await hubContext.Clients
            .Groups([
                $"contract-{payload.MemberPackageId}",
                PaymentHub.AdminPaymentsGroup,
                PaymentHub.CustomerDisplayGroup
            ])
            .SendAsync("ContractSigned", payload, cancellationToken);
    }
}
