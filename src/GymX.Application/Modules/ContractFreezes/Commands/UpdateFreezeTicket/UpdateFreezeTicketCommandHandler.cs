using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.UpdateFreezeTicket;

public sealed class UpdateFreezeTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractFreezeRepository freezeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateFreezeTicketCommand, Result<FreezeTicketDetailDto>>
{
    public async Task<Result<FreezeTicketDetailDto>> Handle(UpdateFreezeTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await freezeRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<FreezeTicketDetailDto>(ContractTicketErrors.FreezeNotFound);

        if (ticket.Status == FreezeTicketStatus.Cancelled)
            return Result.Failure<FreezeTicketDetailDto>(ContractTicketErrors.FreezeCancelled);

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        int? updatedExtensionDays = null;
        if (mp is not null && ticket.Status == FreezeTicketStatus.Active)
        {
            var newExtensionDays = MemberPackageFreezeHistory.CalculateDaysBetween(command.FreezeStartDate, command.ResumeDate);
            var deltaDays = newExtensionDays - ticket.AddedExtensionDays;
            mp.Suspend(command.ResumeDate, command.Reason, command.FreezeStartDate, ticket.TotalAmount, ticket.TicketCode, command.Note);
            if (deltaDays != 0)
            {
                mp.AdjustDatesForFreeze(deltaDays);
            }
            updatedExtensionDays = newExtensionDays;
        }

        ticket.UpdateDetails(command.FreezeStartDate, command.ResumeDate, command.FreezeMonths, command.FreezeDays, command.Reason, command.Note, updatedExtensionDays);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await freezeRepository.GetFreezeTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Cập nhật phiếu bảo lưu",
                $"Đã cập nhật phiếu bảo lưu {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<FreezeTicketDetailDto>(ContractTicketErrors.FreezeUpdateFailed);
    }
}
