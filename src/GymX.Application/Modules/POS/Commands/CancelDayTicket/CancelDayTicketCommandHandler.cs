using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.CancelDayTicket;

public sealed class CancelDayTicketCommandHandler(
    IDayTicketRepository dayTicketRepository,
    IInvoiceRepository invoiceRepository,
    IUserRepository userRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<CancelDayTicketCommand, Result<DayTicketDto>>
{
    public async Task<Result<DayTicketDto>> Handle(
        CancelDayTicketCommand request,
        CancellationToken cancellationToken)
    {
        var ticket = await dayTicketRepository.GetByIdAsync(request.Id, cancellationToken);
        if (ticket == null)
        {
            return Result.Failure<DayTicketDto>(DayTicketErrors.NotFound);
        }

        if (ticket.Status == TicketStatus.Used)
        {
            return Result.Failure<DayTicketDto>(DayTicketErrors.AlreadyUsed);
        }

        if (ticket.Status == TicketStatus.Cancelled)
        {
            return Result.Failure<DayTicketDto>(DayTicketErrors.AlreadyCancelled);
        }

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var staff = currentUserId.HasValue ? await userRepository.GetByIdAsync(currentUserId.Value, cancellationToken) : null;
        var staffName = staff != null ? (!string.IsNullOrWhiteSpace(staff.FullName) ? staff.FullName : staff.Email) : currentUserService.Email;
        var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Hủy vé tại quầy" : request.Reason.Trim();

        if (ticket.InvoiceId.HasValue)
        {
            var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
            var siblingTickets = await dayTicketRepository.GetByInvoiceIdAsync(ticket.InvoiceId.Value, cancellationToken);

            if (ticket.Status == TicketStatus.PendingPayment)
            {
                if (invoice is not null && invoice.Status == InvoiceStatus.Pending)
                {
                    var pendingPayment = await invoiceRepository.GetPaymentByInvoiceIdAsync(invoice.Id, cancellationToken);
                    if (pendingPayment is not null &&
                        pendingPayment.Status == PaymentTransactionStatus.Pending &&
                        long.TryParse(pendingPayment.GatewayTransactionRef, out var orderCode))
                    {
                        try
                        {
                            await paymentService.CancelPaymentAsync(orderCode, cancellationToken);
                        }
                        catch
                        {
                        }
                        pendingPayment.Cancel();
                    }

                    invoice.Cancel();
                    await invoiceRepository.UpdateAsync(invoice, cancellationToken);
                }

                foreach (var sibling in siblingTickets.Where(t => t.Status == TicketStatus.PendingPayment))
                {
                    sibling.Cancel(reason, staffName);
                    dayTicketRepository.Update(sibling);
                }
            }
            else
            {
                ticket.Cancel(reason, staffName);
                dayTicketRepository.Update(ticket);

                var allOthersCancelled = siblingTickets
                    .Where(t => t.Id != ticket.Id)
                    .All(t => t.Status == TicketStatus.Cancelled);

                if (allOthersCancelled && invoice is not null && invoice.Status != InvoiceStatus.Cancelled)
                {
                    invoice.Cancel();
                    await invoiceRepository.UpdateAsync(invoice, cancellationToken);
                }
            }
        }
        else
        {
            ticket.Cancel(reason, staffName);
            dayTicketRepository.Update(ticket);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = await dayTicketRepository.GetTicketDetailByIdAsync(ticket.Id, cancellationToken);
        await notificationService.NotifyActivityAsync(
            "Hủy vé ngày",
            $"Đã hủy vé ngày {ticket.TicketCode} ({dto?.CustomerName ?? ticket.GuestName ?? "Khách vãng lai"}) • Lý do: {reason}.",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return dto is not null
            ? Result.Success(dto)
            : Result.Failure<DayTicketDto>(DayTicketErrors.NotFound);
    }
}
