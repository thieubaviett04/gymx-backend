using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Commands.CancelRenewalTicket;

public sealed class CancelRenewalTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractRenewalRepository renewalRepository,
    IInvoiceRepository invoiceRepository,
    IContractTicketLifecycleService lifecycleService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository electronicContractRepository)
    : IRequestHandler<CancelRenewalTicketCommand, Result<RenewalTicketDetailDto>>
{
    public async Task<Result<RenewalTicketDetailDto>> Handle(
        CancelRenewalTicketCommand command,
        CancellationToken cancellationToken)
    {
        var renewalTicket = await renewalRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (renewalTicket is null)
        {
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalNotFound);
        }

        if (renewalTicket.Status == RenewalTicketStatus.Cancelled)
        {
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalAlreadyCancelled);
        }

        var memberPackage = await memberPackageRepository.GetByIdAsync(renewalTicket.MemberPackageId, cancellationToken);
        if (memberPackage is not null &&
            (memberPackage.Status == MemberPackageStatus.Cancelled ||
             memberPackage.Status == MemberPackageStatus.TransferredOut))
        {
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.CannotCancelRenewalOnInactivePackage);
        }

        var electronicContract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Renewal,
            renewalTicket.Id,
            cancellationToken);

        var pendingInvoice = renewalTicket.InvoiceId.HasValue
            ? await invoiceRepository.GetByIdAsync(renewalTicket.InvoiceId.Value, cancellationToken)
            : null;

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            lifecycleService.RevertRenewalOnCancel(
                renewalTicket,
                memberPackage,
                command.Reason,
                currentUserService.Email ?? ElectronicContractDefaults.SystemActorName);

            if (electronicContract is not null && !electronicContract.IsSigned() && !electronicContract.IsCancelled())
            {
                electronicContract.MarkCancelled();
                electronicContractRepository.Update(electronicContract);
            }

            if (pendingInvoice is not null && pendingInvoice.Status == InvoiceStatus.Pending)
            {
                pendingInvoice.Cancel();
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var detailDto = await renewalRepository.GetRenewalTicketDetailAsync(renewalTicket.Id, cancellationToken);
        if (detailDto is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Hủy phiếu gia hạn",
                $"Đã hủy phiếu gia hạn {renewalTicket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detailDto is not null
            ? Result.Success(detailDto)
            : Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalCancelFailed);
    }
}
