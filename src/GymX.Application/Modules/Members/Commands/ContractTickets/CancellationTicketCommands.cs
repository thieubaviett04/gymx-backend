using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Members.Helpers;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Members;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ContractTickets;

public record CreateCancellationTicketCommand(
    Guid MemberId,
    Guid PackageId,
    DateOnly? CancelDate = null,
    decimal CancelFee = 0m,
    decimal RefundAmount = 0m,
    DateOnly? RefundDate = null,
    string? RefundPaymentMethod = null,
    string? TicketCode = null,
    string? Reason = null,
    string? Note = null) : IRequest<Result<CancellationTicketDetailDto>>;

public class CreateCancellationTicketCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageCancellationHistory> cancellationRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeRepository,
    IGenericRepository<MemberPackageRenewalHistory> renewalRepository,
    IInvoiceRepository invoiceRepository,
    IGenericRepository<Invoice> invoiceGenericRepository,
    IGenericRepository<Expense> expenseRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCancellationTicketCommand, Result<CancellationTicketDetailDto>>
{
    public async Task<Result<CancellationTicketDetailDto>> Handle(CreateCancellationTicketCommand command, CancellationToken cancellationToken)
    {
        var mp = await memberPackageRepository.GetByIdAndMemberIdAsync(command.PackageId, command.MemberId, cancellationToken);
        if (mp is null)
            return Result.Failure<CancellationTicketDetailDto>(Error.NotFound("MemberPackage.NotFound", "Không tìm thấy hợp đồng."));

        if (mp.Status == MemberPackageStatus.Cancelled || mp.Status == MemberPackageStatus.TransferredOut)
            return Result.Failure<CancellationTicketDetailDto>(Error.Conflict("MemberPackage.InvalidStatus", "Hợp đồng đã hủy hoặc đã sang nhượng."));

        if (command.CancelFee < 0 || command.RefundAmount < 0)
            return Result.Failure<CancellationTicketDetailDto>(Error.Validation("Cancellation.InvalidAmount", "Phí hủy và số tiền hoàn không được âm."));

        var invoices = (await invoiceGenericRepository.GetAllAsync(cancellationToken)).Where(i => i.ReferenceId == mp.Id).ToList();
        var totalPaid = invoices
            .Where(i =>
                string.Equals(i.Status, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageFreeze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageTransfer, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageCancellation, StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);

        if (command.RefundAmount > totalPaid)
            return Result.Failure<CancellationTicketDetailDto>(Error.Validation("Cancellation.RefundExceedsPaid", "Số tiền hoàn không được vượt quá tổng đã thu."));

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var cancelDate = command.CancelDate ?? todayVn;
        if (cancelDate < todayVn)
        {
            return Result.Failure<CancellationTicketDetailDto>(
                Error.Validation("MemberPackage.PastCancelDateNotAllowed", "Ngày hủy không được nhỏ hơn ngày hiện tại."));
        }
        var totalDays = Math.Max(1, mp.EndDate.DayNumber - mp.StartDate.DayNumber);
        var remainingDays = Math.Max(0, mp.EndDate.DayNumber - todayVn.DayNumber);
        var usedValue = mp.TotalSessions.HasValue && mp.TotalSessions.Value > 0
            ? Math.Round(mp.PriceAtPurchase * (mp.UsedSessions ?? 0) / mp.TotalSessions.Value, 0, MidpointRounding.AwayFromZero)
            : Math.Round(mp.PriceAtPurchase * Math.Clamp(totalDays - remainingDays, 0, totalDays) / totalDays, 0, MidpointRounding.AwayFromZero);

        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? VatPricingHelper.GenerateTicketCode("HUY")
            : command.TicketCode.Trim();

        var previousStatus = mp.Status;
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var currentUserName = currentUserService.Email ?? "System";

        Guid? expenseId = null;
        Expense? refundExpense = null;
        if (command.RefundAmount > 0)
        {
            var expenseCode = $"CHI-{todayVn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
            refundExpense = Expense.Create(
                expenseCode,
                ExpenseCategory.Other,
                command.RefundAmount,
                command.RefundDate ?? cancelDate,
                $"Hoàn tiền hủy hợp đồng {mp.ContractNumber ?? mp.Id.ToString()[..8]} - Phiếu {ticketCode}",
                currentUserId ?? Guid.Empty);
            expenseId = refundExpense.Id;
        }

        var remainingValue = Math.Max(0m, totalPaid - usedValue);
        Invoice? cancelFeeInvoice = null;
        Payment? cancelFeePayment = null;
        if (command.CancelFee > 0m && command.RefundAmount <= 0m)
        {
            var netCollectableFee = Math.Max(0m, command.CancelFee - remainingValue);
            if (netCollectableFee > 0m)
            {
                var nowUtc = DateTime.UtcNow;
                var memberDetail = await memberRepository.GetMemberDetailByIdAsync(mp.MemberId, cancellationToken);
                var customerName = memberDetail?.FullName ?? mp.MemberId.ToString()[..8];
                var customerPhone = memberDetail?.PhoneNumber;
                var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(DateOnly.FromDateTime(nowUtc.AddHours(7)), cancellationToken);
                cancelFeeInvoice = Invoice.CreatePaid(
                    invoiceNumber,
                    InvoiceReferenceType.PackageCancellation,
                    mp.Id,
                    netCollectableFee,
                    netCollectableFee,
                    nowUtc,
                    mp.MemberId,
                    customerName,
                    customerPhone,
                    currentUserId,
                    description: $"Phí hủy hợp đồng {mp.ContractNumber ?? mp.Id.ToString()[..8]} - Phiếu {ticketCode}");
                cancelFeePayment = Payment.CreateSuccess(
                    cancelFeeInvoice.Id,
                    PaymentMethodType.Cash,
                    netCollectableFee,
                    nowUtc,
                    $"PAY-{invoiceNumber}",
                    currentUserId);
            }
        }

        var ticket = MemberPackageCancellationHistory.Create(
            ticketCode,
            mp.Id,
            mp.MemberId,
            cancelDate,
            totalPaid,
            usedValue,
            command.CancelFee,
            command.RefundAmount,
            command.RefundAmount > 0 ? (command.RefundDate ?? cancelDate) : null,
            command.RefundPaymentMethod ?? PaymentMethodType.Cash,
            expenseId,
            command.Reason,
            command.Note,
            previousStatus,
            currentUserName);

        mp.Cancel(command.Reason, currentUserName);

        var activeOrScheduledFreezes = (await freezeRepository.GetAllAsync(cancellationToken))
            .Where(f => f.MemberPackageId == mp.Id &&
                 (f.Status == FreezeTicketStatus.Active ||
                  f.Status == FreezeTicketStatus.Scheduled ||
                  f.Status == FreezeTicketStatus.PendingPayment))
            .ToList();
        foreach (var freezeTicket in activeOrScheduledFreezes)
        {
            freezeTicket.Cancel("Hợp đồng đã bị hủy", currentUserName);
        }

        var pendingRenewals = (await renewalRepository.GetAllAsync(cancellationToken))
            .Where(r => r.MemberPackageId == mp.Id && r.Status == RenewalTicketStatus.PendingPayment)
            .ToList();
        foreach (var renewalTicket in pendingRenewals)
        {
            renewalTicket.Cancel("Hợp đồng đã bị hủy", currentUserName);
        }

        foreach (var inv in invoices.Where(i => i.Status == "PENDING"))
        {
            inv.Cancel();
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (cancelFeeInvoice is not null)
            {
                await invoiceRepository.AddAsync(cancelFeeInvoice, cancellationToken);
            }
            if (cancelFeePayment is not null)
            {
                await invoiceRepository.AddPaymentAsync(cancelFeePayment, cancellationToken);
            }
            if (refundExpense is not null)
            {
                await expenseRepository.AddAsync(refundExpense, cancellationToken);
            }
            await cancellationRepository.AddAsync(ticket, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var detail = await memberPackageRepository.GetCancellationTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Phiếu hủy hợp đồng",
                $"Đã lập phiếu hủy hợp đồng {mp.ContractNumber ?? detail.TicketCode} (Lý do: {command.Reason}).",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<CancellationTicketDetailDto>(Error.Failure("Cancellation.CreateFailed", "Không thể tạo phiếu hủy."));
    }
}

public record RevokeCancellationTicketCommand(Guid TicketId, string? Reason = null) : IRequest<Result<CancellationTicketDetailDto>>;

public class RevokeCancellationTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageCancellationHistory> cancellationRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeRepository,
    IGenericRepository<Expense> expenseRepository,
    IGenericRepository<Invoice> invoiceGenericRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RevokeCancellationTicketCommand, Result<CancellationTicketDetailDto>>
{
    public async Task<Result<CancellationTicketDetailDto>> Handle(RevokeCancellationTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await cancellationRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<CancellationTicketDetailDto>(Error.NotFound("CancellationTicket.NotFound", "Không tìm thấy phiếu hủy."));

        if (ticket.Status == CancellationTicketStatus.Revoked)
            return Result.Failure<CancellationTicketDetailDto>(Error.Conflict("CancellationTicket.AlreadyRevoked", "Phiếu hủy đã được thu hồi."));

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (mp is null)
            return Result.Failure<CancellationTicketDetailDto>(Error.NotFound("MemberPackage.NotFound", "Không tìm thấy hợp đồng."));

        ticket.Revoke(currentUserService.Email ?? "System", command.Reason);
        mp.RevokeCancel(ticket.PreviousPackageStatus);

        if (mp.Status == MemberPackageStatus.Suspended)
        {
            var autoCancelledFreeze = (await freezeRepository.GetAllAsync(cancellationToken))
                .Where(f => f.MemberPackageId == mp.Id &&
                     f.Status == FreezeTicketStatus.Cancelled &&
                     f.CancelReason == "Hợp đồng đã bị hủy")
                .OrderByDescending(f => f.CancelledAt)
                .FirstOrDefault();

            if (autoCancelledFreeze is not null)
            {
                autoCancelledFreeze.RevokeCancel();
            }
            else
            {
                mp.Reinstate(0);
            }
        }

        if (ticket.ExpenseId.HasValue)
        {
            var expense = await expenseRepository.GetByIdAsync(ticket.ExpenseId.Value, cancellationToken);
            if (expense is not null && expense.Status != ExpenseStatus.Cancelled)
            {
                var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : Guid.Empty;
                var cancelReason = string.IsNullOrWhiteSpace(command.Reason)
                    ? $"Thu hồi phiếu hủy hợp đồng {ticket.TicketCode}"
                    : $"Thu hồi phiếu hủy {ticket.TicketCode}: {command.Reason.Trim()}";
                expense.Cancel(currentUserId, cancelReason);
            }
        }

        var cancelFeeInvoices = (await invoiceGenericRepository.GetAllAsync(cancellationToken))
            .Where(i =>
                i.ReferenceId == ticket.MemberPackageId &&
                i.ReferenceType == InvoiceReferenceType.PackageCancellation &&
                i.Status != InvoiceStatus.Cancelled)
            .ToList();
        foreach (var inv in cancelFeeInvoices)
        {
            inv.Cancel();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberPackageRepository.GetCancellationTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Thu hồi phiếu hủy hợp đồng",
                $"Đã thu hồi phiếu hủy {detail.TicketCode} cho hợp đồng {mp.ContractNumber ?? mp.Id.ToString()}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<CancellationTicketDetailDto>(Error.Failure("Cancellation.RevokeFailed", "Không thể thu hồi phiếu hủy."));
    }
}

public record UpdateCancellationTicketCommand(
    Guid TicketId,
    decimal CancelFee,
    decimal RefundAmount,
    DateOnly? RefundDate,
    string? Reason,
    string? Note) : IRequest<Result<CancellationTicketDetailDto>>;

public class UpdateCancellationTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageCancellationHistory> cancellationRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateCancellationTicketCommand, Result<CancellationTicketDetailDto>>
{
    public async Task<Result<CancellationTicketDetailDto>> Handle(UpdateCancellationTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await cancellationRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<CancellationTicketDetailDto>(Error.NotFound("CancellationTicket.NotFound", "Không tìm thấy phiếu hủy."));

        if (ticket.Status == CancellationTicketStatus.Revoked)
            return Result.Failure<CancellationTicketDetailDto>(Error.Conflict("CancellationTicket.Revoked", "Không thể sửa phiếu đã thu hồi."));

        ticket.UpdateDetails(command.CancelFee, command.RefundAmount, command.RefundDate, command.Reason, command.Note);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberPackageRepository.GetCancellationTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Cập nhật phiếu hủy hợp đồng",
                $"Đã cập nhật phiếu hủy {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<CancellationTicketDetailDto>(Error.Failure("Cancellation.UpdateFailed", "Không thể cập nhật phiếu hủy."));
    }
}

public record DeleteCancellationTicketCommand(Guid TicketId) : IRequest<Result<bool>>;

public class DeleteCancellationTicketCommandHandler(
    IGenericRepository<MemberPackageCancellationHistory> cancellationRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteCancellationTicketCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(DeleteCancellationTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await cancellationRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null || ticket.Status == CancellationTicketStatus.Deleted)
            return Result.Failure<bool>(Error.NotFound("CancellationTicket.NotFound", "Không tìm thấy phiếu hủy."));

        if (ticket.Status != CancellationTicketStatus.Revoked)
            return Result.Failure<bool>(Error.Conflict("CancellationTicket.NotRevoked", "Chỉ có thể xóa phiếu hủy đã thu hồi."));

        ticket.SoftDelete();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Xóa phiếu hủy hợp đồng",
            $"Đã xóa phiếu hủy {ticket.TicketCode}.",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
