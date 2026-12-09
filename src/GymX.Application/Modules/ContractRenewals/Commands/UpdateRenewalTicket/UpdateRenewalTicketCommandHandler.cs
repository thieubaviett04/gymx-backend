using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Commands.UpdateRenewalTicket;

public sealed class UpdateRenewalTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractRenewalRepository renewalRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateRenewalTicketCommand, Result<RenewalTicketDetailDto>>
{
    public async Task<Result<RenewalTicketDetailDto>> Handle(UpdateRenewalTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await renewalRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalNotFound);

        if (ticket.Status == RenewalTicketStatus.Cancelled)
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalCancelled);

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (mp is not null && (mp.Status == MemberPackageStatus.Cancelled || mp.Status == MemberPackageStatus.TransferredOut))
            return Result.Failure<RenewalTicketDetailDto>(
                Error.Conflict(MemberPackageErrors.InvalidStatus.Code, "Không thể sửa phiếu gia hạn trên hợp đồng đã hủy hoặc đã sang nhượng."));

        if (mp is not null && ticket.Status == RenewalTicketStatus.Active)
        {
            var deltaSessions = command.AddedSessions - ticket.AddedSessions;
            mp.Renew(command.NewEndDate, deltaSessions == 0 ? null : deltaSessions, 0m, 0m, mp.Status == MemberPackageStatus.Expired ? MemberPackageStatus.Expired : null);
        }

        ticket.UpdateDetails(command.AddedMonths, command.AddedDays, command.AddedSessions, command.ExtensionDate, command.NewEndDate, command.Note);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await renewalRepository.GetRenewalTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Cập nhật phiếu gia hạn",
                $"Đã cập nhật phiếu gia hạn {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalUpdateFailed);
    }
}
