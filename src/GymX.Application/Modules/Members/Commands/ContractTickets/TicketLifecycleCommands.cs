using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Members;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ContractTickets;

public record UpdateRenewalTicketCommand(
    Guid TicketId,
    int AddedMonths,
    int AddedDays,
    int AddedSessions,
    DateOnly ExtensionDate,
    DateOnly NewEndDate,
    string? Note) : IRequest<Result<RenewalTicketDetailDto>>;

public class UpdateRenewalTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageRenewalHistory> renewalRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateRenewalTicketCommand, Result<RenewalTicketDetailDto>>
{
    public async Task<Result<RenewalTicketDetailDto>> Handle(UpdateRenewalTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await renewalRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<RenewalTicketDetailDto>(Error.NotFound("RenewalTicket.NotFound", "Không tìm thấy phiếu gia hạn."));

        if (ticket.Status == RenewalTicketStatus.Cancelled)
            return Result.Failure<RenewalTicketDetailDto>(Error.Conflict("RenewalTicket.Cancelled", "Không thể sửa phiếu đã hủy."));

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (mp is not null && (mp.Status == MemberPackageStatus.Cancelled || mp.Status == MemberPackageStatus.TransferredOut))
            return Result.Failure<RenewalTicketDetailDto>(Error.Conflict("MemberPackage.InvalidStatus", "Không thể sửa phiếu gia hạn trên hợp đồng đã hủy hoặc đã sang nhượng."));

        if (mp is not null && ticket.Status == RenewalTicketStatus.Active)
        {
            var deltaSessions = command.AddedSessions - ticket.AddedSessions;
            mp.Renew(command.NewEndDate, deltaSessions == 0 ? null : deltaSessions, 0m, 0m, mp.Status == MemberPackageStatus.Expired ? MemberPackageStatus.Expired : null);
        }

        ticket.UpdateDetails(command.AddedMonths, command.AddedDays, command.AddedSessions, command.ExtensionDate, command.NewEndDate, command.Note);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberPackageRepository.GetRenewalTicketDetailAsync(ticket.Id, cancellationToken);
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
            : Result.Failure<RenewalTicketDetailDto>(Error.Failure("RenewalTicket.UpdateFailed", "Không thể cập nhật phiếu gia hạn."));
    }
}

public record CancelRenewalTicketCommand(Guid TicketId, string? Reason = null) : IRequest<Result<RenewalTicketDetailDto>>;

public class CancelRenewalTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageRenewalHistory> renewalRepository,
    IInvoiceRepository invoiceRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelRenewalTicketCommand, Result<RenewalTicketDetailDto>>
{
    public async Task<Result<RenewalTicketDetailDto>> Handle(CancelRenewalTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await renewalRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<RenewalTicketDetailDto>(Error.NotFound("RenewalTicket.NotFound", "Không tìm thấy phiếu gia hạn."));

        if (ticket.Status == RenewalTicketStatus.Cancelled)
            return Result.Failure<RenewalTicketDetailDto>(Error.Conflict("RenewalTicket.AlreadyCancelled", "Phiếu gia hạn đã hủy."));

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (mp is not null && (mp.Status == MemberPackageStatus.Cancelled || mp.Status == MemberPackageStatus.TransferredOut))
            return Result.Failure<RenewalTicketDetailDto>(Error.Conflict("MemberPackage.InvalidStatus", "Không thể hủy phiếu gia hạn trên hợp đồng đã hủy hoặc đã sang nhượng."));

        if (mp is not null && ticket.Status == RenewalTicketStatus.Active)
        {
            var preVat = Math.Max(0m, ticket.TotalAmount - ticket.VatAmount);
            var targetStatus = !string.IsNullOrWhiteSpace(ticket.PreviousPackageStatus)
                ? ticket.PreviousPackageStatus
                : (mp.Status == MemberPackageStatus.Suspended ? MemberPackageStatus.Suspended : MemberPackageStatus.Active);
            mp.Renew(ticket.PreviousEndDate, ticket.AddedSessions > 0 ? -ticket.AddedSessions : null, -preVat, -ticket.VatAmount, targetStatus);
        }

        ticket.Cancel(command.Reason, currentUserService.Email ?? "System");

        if (ticket.InvoiceId.HasValue)
        {
            var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
            if (invoice is not null && invoice.Status == InvoiceStatus.Pending)
            {
                invoice.Cancel();
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberPackageRepository.GetRenewalTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Hủy phiếu gia hạn",
                $"Đã hủy phiếu gia hạn {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<RenewalTicketDetailDto>(Error.Failure("RenewalTicket.CancelFailed", "Không thể hủy phiếu gia hạn."));
    }
}

public record UpdateFreezeTicketCommand(
    Guid TicketId,
    DateOnly FreezeStartDate,
    DateOnly ResumeDate,
    int FreezeMonths,
    int FreezeDays,
    string? Reason,
    string? Note) : IRequest<Result<FreezeTicketDetailDto>>;

public class UpdateFreezeTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateFreezeTicketCommand, Result<FreezeTicketDetailDto>>
{
    public async Task<Result<FreezeTicketDetailDto>> Handle(UpdateFreezeTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await freezeRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<FreezeTicketDetailDto>(Error.NotFound("FreezeTicket.NotFound", "Không tìm thấy phiếu bảo lưu."));

        if (ticket.Status == FreezeTicketStatus.Cancelled)
            return Result.Failure<FreezeTicketDetailDto>(Error.Conflict("FreezeTicket.Cancelled", "Không thể sửa phiếu đã hủy."));

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        int? updatedExtensionDays = null;
        if (mp is not null && ticket.Status == FreezeTicketStatus.Active)
        {
            var newExtensionDays = Math.Max(0, command.ResumeDate.DayNumber - command.FreezeStartDate.DayNumber);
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

        var detail = await memberPackageRepository.GetFreezeTicketDetailAsync(ticket.Id, cancellationToken);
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
            : Result.Failure<FreezeTicketDetailDto>(Error.Failure("FreezeTicket.UpdateFailed", "Không thể cập nhật phiếu bảo lưu."));
    }
}

public record CancelFreezeTicketCommand(Guid TicketId, string? Reason = null) : IRequest<Result<FreezeTicketDetailDto>>;

public class CancelFreezeTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeRepository,
    IInvoiceRepository invoiceRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelFreezeTicketCommand, Result<FreezeTicketDetailDto>>
{
    public async Task<Result<FreezeTicketDetailDto>> Handle(CancelFreezeTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await freezeRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<FreezeTicketDetailDto>(Error.NotFound("FreezeTicket.NotFound", "Không tìm thấy phiếu bảo lưu."));

        if (ticket.Status == FreezeTicketStatus.Cancelled)
            return Result.Failure<FreezeTicketDetailDto>(Error.Conflict("FreezeTicket.AlreadyCancelled", "Phiếu bảo lưu đã hủy."));

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (mp is not null)
        {
            if (ticket.Status == FreezeTicketStatus.Active)
            {
                if (mp.Status == MemberPackageStatus.Suspended)
                {
                    mp.Reinstate(0);
                    mp.AdjustDatesForFreeze(-ticket.AddedExtensionDays);
                }
            }
            else if (ticket.Status == FreezeTicketStatus.EarlyResumed || ticket.Status == FreezeTicketStatus.Resumed)
            {
                var actualDays = Math.Max(0, (ticket.ActualResumeDate ?? ticket.ResumeDate).DayNumber - ticket.FreezeStartDate.DayNumber);
                mp.AdjustDatesForFreeze(-actualDays);
            }
        }

        ticket.Cancel(command.Reason, currentUserService.Email ?? "System");

        if (ticket.InvoiceId.HasValue)
        {
            var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
            if (invoice is not null && invoice.Status == InvoiceStatus.Pending)
            {
                invoice.Cancel();
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberPackageRepository.GetFreezeTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Hủy phiếu bảo lưu",
                $"Đã hủy phiếu bảo lưu {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<FreezeTicketDetailDto>(Error.Failure("FreezeTicket.CancelFailed", "Không thể hủy phiếu bảo lưu."));
    }
}

public record DeleteFreezeTicketCommand(Guid TicketId) : IRequest<Result<bool>>;

public class DeleteFreezeTicketCommandHandler(
    IGenericRepository<MemberPackageFreezeHistory> freezeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteFreezeTicketCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(DeleteFreezeTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await freezeRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null || ticket.Status == FreezeTicketStatus.Deleted)
            return Result.Failure<bool>(Error.NotFound("FreezeTicket.NotFound", "Không tìm thấy phiếu bảo lưu."));

        if (ticket.Status != FreezeTicketStatus.Cancelled)
            return Result.Failure<bool>(Error.Conflict("FreezeTicket.NotCancelled", "Chỉ có thể xóa phiếu bảo lưu đã hủy."));

        ticket.SoftDelete();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Xóa phiếu bảo lưu",
            $"Đã xóa phiếu bảo lưu {ticket.TicketCode}.",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}

public record UpdateTransferTicketCommand(
    Guid TicketId,
    string? FeePayer) : IRequest<Result<TransferTicketDetailDto>>;

public class UpdateTransferTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageTransferHistory> transferRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateTransferTicketCommand, Result<TransferTicketDetailDto>>
{
    public async Task<Result<TransferTicketDetailDto>> Handle(UpdateTransferTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await transferRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<TransferTicketDetailDto>(Error.NotFound("TransferTicket.NotFound", "Không tìm thấy phiếu sang nhượng."));

        if (ticket.Status == TransferTicketStatus.Cancelled)
            return Result.Failure<TransferTicketDetailDto>(Error.Conflict("TransferTicket.Cancelled", "Không thể sửa phiếu đã hủy."));

        ticket.UpdateDetails(null, null, command.FeePayer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberPackageRepository.GetTransferTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Cập nhật phiếu chuyển nhượng",
                $"Đã cập nhật phiếu chuyển nhượng {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<TransferTicketDetailDto>(Error.Failure("TransferTicket.UpdateFailed", "Không thể cập nhật phiếu sang nhượng."));
    }
}

public record CancelTransferTicketCommand(Guid TicketId, string? Reason = null) : IRequest<Result<TransferTicketDetailDto>>;

public class CancelTransferTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageTransferHistory> transferRepository,
    IInvoiceRepository invoiceRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelTransferTicketCommand, Result<TransferTicketDetailDto>>
{
    public async Task<Result<TransferTicketDetailDto>> Handle(CancelTransferTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await transferRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<TransferTicketDetailDto>(Error.NotFound("TransferTicket.NotFound", "Không tìm thấy phiếu sang nhượng."));

        if (ticket.Status == TransferTicketStatus.Cancelled)
            return Result.Failure<TransferTicketDetailDto>(Error.Conflict("TransferTicket.AlreadyCancelled", "Phiếu sang nhượng đã hủy."));

        await ContractTicketActivationHelper.RevertTransferOnCancelAsync(
            ticket,
            memberPackageRepository,
            command.Reason,
            currentUserService.Email ?? "System",
            cancellationToken);

        if (ticket.InvoiceId.HasValue)
        {
            var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
            if (invoice is not null && invoice.Status == InvoiceStatus.Pending)
            {
                invoice.Cancel();
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await memberPackageRepository.GetTransferTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Hủy phiếu chuyển nhượng",
                $"Đã hủy phiếu chuyển nhượng {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }
        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<TransferTicketDetailDto>(Error.Failure("TransferTicket.CancelFailed", "Không thể hủy phiếu sang nhượng."));
    }
}

public record PayMemberPackageCommand(
    Guid MemberId,
    Guid PackageId,
    decimal Amount,
    string PaymentMethod = "CASH",
    string? Note = null) : IRequest<Result<MemberPackageDetailDto>>;

public class PayMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IInvoiceRepository invoiceRepository,
    IGenericRepository<Invoice> invoiceGenericRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<PayMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(PayMemberPackageCommand command, CancellationToken cancellationToken)
    {
        var mp = await memberPackageRepository.GetByIdAndMemberIdAsync(command.PackageId, command.MemberId, cancellationToken);
        if (mp is null)
            return Result.Failure<MemberPackageDetailDto>(Error.NotFound("MemberPackage.NotFound", "Không tìm thấy hợp đồng."));

        var package = await packageRepository.GetByIdAsync(mp.PackageId, cancellationToken);
        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(command.MemberId, cancellationToken);
        var customerName = memberDetail?.FullName ?? mp.MemberId.ToString()[..8];
        var customerPhone = memberDetail?.PhoneNumber;
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;

        var invoices = (await invoiceGenericRepository.GetAllAsync(cancellationToken)).Where(i => i.ReferenceId == mp.Id).ToList();
        var totalPaid = invoices
            .Where(i =>
                string.Equals(i.Status, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageFreeze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageTransfer, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageCancellation, StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);
        var remainingDebt = Math.Max(0m, mp.PriceAtPurchase + mp.VatAmount - totalPaid);
        var payAmount = command.Amount > 0 ? command.Amount : remainingDebt;

        foreach (var pendingInv in invoices.Where(i =>
            string.Equals(i.Status, InvoiceStatus.Pending, StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(i.ReferenceType, InvoiceReferenceType.Package, StringComparison.OrdinalIgnoreCase) ||
             string.Equals(i.ReferenceType, InvoiceReferenceType.PtSession, StringComparison.OrdinalIgnoreCase))))
        {
            var oldPayment = await invoiceRepository.GetPaymentByInvoiceIdAsync(pendingInv.Id, cancellationToken);
            if (oldPayment is not null && oldPayment.Status == PaymentTransactionStatus.Pending)
            {
                if (long.TryParse(oldPayment.GatewayTransactionRef, out var oldOrderCode))
                {
                    try
                    {
                        await paymentService.CancelPaymentAsync(oldOrderCode, cancellationToken);
                    }
                    catch
                    {
                        // Ignore gateway cancel error if link already expired/cancelled
                    }
                }
                oldPayment.Cancel();
            }
            pendingInv.Cancel();
        }

        var nowUtc = DateTime.UtcNow;
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(DateOnly.FromDateTime(nowUtc.AddHours(7)), cancellationToken);
        var referenceType = await PaymentGatewayHelper.ResolvePackageReferenceTypeAsync(packageRepository, package, cancellationToken);

        var isOnlineGateway = PaymentGatewayHelper.IsOnlineGateway(command.PaymentMethod);
        PaymentGatewayInfoDto? paymentInfo = null;
        Invoice invoice;
        Payment payment;

        if (isOnlineGateway && payAmount > 0)
        {
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    OrderCode: orderCode,
                    Amount: payAmount,
                    Description: $"Thanh toan {mp.ContractNumber ?? package?.PackageCode ?? "HD"}",
                    BuyerName: customerName,
                    BuyerEmail: memberDetail?.Email,
                    BuyerPhone: customerPhone),
                cancellationToken);

            if (!gatewayResult.IsSuccess)
                return Result.Failure<MemberPackageDetailDto>(gatewayResult.Error);

            invoice = Invoice.Create(invoiceNumber, referenceType, mp.Id, payAmount, payAmount, mp.MemberId, customerName, customerPhone, currentUserId, description: $"Thanh toán hợp đồng {mp.ContractNumber ?? package?.Name ?? mp.Id.ToString()[..8]}");
            payment = Payment.Create(invoice.Id, PaymentMethodType.VietQr, payAmount, orderCode.ToString(), currentUserId, null, gatewayResult.Value.ExpiresAt);
            paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, payAmount);
        }
        else
        {
            invoice = Invoice.CreatePaid(invoiceNumber, referenceType, mp.Id, payAmount, payAmount, nowUtc, mp.MemberId, customerName, customerPhone, currentUserId, description: $"Thanh toán hợp đồng {mp.ContractNumber ?? package?.Name ?? mp.Id.ToString()[..8]}");
            payment = Payment.CreateSuccess(invoice.Id, PaymentMethodType.Cash, payAmount, nowUtc, $"PAY-{invoiceNumber}", currentUserId);
            if (mp.Status == MemberPackageStatus.PendingPayment)
            {
                mp.Activate();
            }
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await invoiceRepository.AddAsync(invoice, cancellationToken);
            await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var contractRef = mp.ContractNumber ?? package?.Name ?? "hội viên";
        await notificationService.NotifyActivityAsync(
            "Thanh toán hợp đồng hội viên",
            $"đã thu {NotificationFormatter.Currency(payAmount)} ({NotificationFormatter.PaymentMethod(command.PaymentMethod)}) cho hợp đồng {contractRef}.",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result.Success(new MemberPackageDetailDto
        {
            Id = mp.Id,
            PackageId = mp.PackageId,
            PackageName = package?.Name ?? string.Empty,
            PackageCode = package?.PackageCode ?? string.Empty,
            Status = mp.Status,
            StartDate = mp.StartDate.ToString("yyyy-MM-dd"),
            EndDate = mp.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = mp.TotalSessions,
            UsedSessions = mp.UsedSessions,
            RemainingSessions = mp.RemainingCheckins,
            Price = mp.PriceAtPurchase,
            Note = command.Note ?? mp.NoteForAdmin,
            CreatedDate = mp.CreatedDate,
            PaymentInfo = paymentInfo
        });
    }
}
