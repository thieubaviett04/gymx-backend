using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Application.Modules.ElectronicContracts.Commands.RefreshPendingElectronicContract;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Commands.UpdateRenewalTicket;

public sealed class UpdateRenewalTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractRenewalRepository renewalRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository electronicContractRepository,
    ISender sender)
    : IRequestHandler<UpdateRenewalTicketCommand, Result<RenewalTicketDetailDto>>
{
    public async Task<Result<RenewalTicketDetailDto>> Handle(
        UpdateRenewalTicketCommand command,
        CancellationToken cancellationToken)
    {
        var renewalTicket = await renewalRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (renewalTicket is null)
        {
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalNotFound);
        }

        if (renewalTicket.Status == RenewalTicketStatus.Cancelled)
        {
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalCancelled);
        }

        var electronicContract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Renewal,
            renewalTicket.Id,
            cancellationToken);
        if (electronicContract is not null &&
            (electronicContract.IsSigned() || electronicContract.HasAnyPartySigned()))
        {
            return Result.Failure<RenewalTicketDetailDto>(ElectronicContractErrors.ContractLockedAfterSigning);
        }

        if (renewalTicket.Status != RenewalTicketStatus.PendingSignature)
        {
            return Result.Failure<RenewalTicketDetailDto>(ElectronicContractErrors.ContractLockedAfterSigning);
        }

        var memberPackage = await memberPackageRepository.GetByIdAsync(renewalTicket.MemberPackageId, cancellationToken);
        if (memberPackage is not null &&
            (memberPackage.Status == MemberPackageStatus.Cancelled ||
             memberPackage.Status == MemberPackageStatus.TransferredOut))
        {
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.CannotModifyRenewalOnInactivePackage);
        }

        renewalTicket.UpdateDetails(
            command.AddedMonths,
            command.AddedDays,
            command.AddedSessions,
            command.ExtensionDate,
            command.NewEndDate,
            command.Note);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await sender.Send(
            new RefreshPendingElectronicContractCommand(ElectronicContractDocumentType.Renewal, renewalTicket.Id),
            cancellationToken);

        var detailDto = await renewalRepository.GetRenewalTicketDetailAsync(renewalTicket.Id, cancellationToken);
        if (detailDto is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Cập nhật phiếu gia hạn",
                $"Đã cập nhật phiếu gia hạn {renewalTicket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detailDto is not null
            ? Result.Success(detailDto)
            : Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalUpdateFailed);
    }
}
