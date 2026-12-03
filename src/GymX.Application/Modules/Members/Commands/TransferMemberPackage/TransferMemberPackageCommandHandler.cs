using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Members.Helpers;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Members;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.TransferMemberPackage;

public class TransferMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IInvoiceRepository invoiceRepository,
    IGenericRepository<Invoice> invoiceGenericRepository,
    IGenericRepository<MemberPackageTransferHistory> transferHistoryRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeHistoryRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<TransferMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        TransferMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        if (command.SourceMemberId == command.TargetMemberId)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict("MemberPackage.InvalidTarget", "Không thể chuyển nhượng gói tập cho chính hội viên này."));
        }

        var sourcePackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.SourceMemberId, cancellationToken);

        if (sourcePackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy gói tập của hội viên chuyển nhượng."));
        }

        if (sourcePackage.Status != MemberPackageStatus.Active)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict("MemberPackage.NotActive", "Chỉ có thể chuyển nhượng gói tập đang trong trạng thái hiệu lực."));
        }

        var targetMember = await memberRepository.GetByIdAsync(command.TargetMemberId, cancellationToken);
        if (targetMember is null || targetMember.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("Member.TargetNotFound", "Không tìm thấy thông tin hội viên nhận chuyển nhượng."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var transferDate = command.TransferDate ?? vnToday;
        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? VatPricingHelper.GenerateTicketCode("CN")
            : command.TicketCode;
        var newContractNumber = string.IsNullOrWhiteSpace(command.NewContractNumber)
            ? VatPricingHelper.GenerateTicketCode("HD")
            : command.NewContractNumber;
        var feePayer = string.IsNullOrWhiteSpace(command.FeePayer) ? "RECIPIENT" : command.FeePayer;

        var totalDays = Math.Max(1, sourcePackage.EndDate.DayNumber - sourcePackage.StartDate.DayNumber);
        var remainingDays = Math.Max(1, sourcePackage.EndDate > transferDate ? sourcePackage.EndDate.DayNumber - transferDate.DayNumber : 30);

        var sourceInvoices = (await invoiceGenericRepository.GetAllAsync(cancellationToken)).Where(i => i.ReferenceId == sourcePackage.Id).ToList();
        var sourcePaid = sourceInvoices.Where(i => i.Status == "PAID").Sum(i => i.TotalAmount);
        var transferredDebt = Math.Max(0m, sourcePackage.PriceAtPurchase - sourcePaid);
        var usedValue = sourcePackage.TotalSessions.HasValue && sourcePackage.TotalSessions.Value > 0
            ? Math.Round(sourcePackage.PriceAtPurchase * (sourcePackage.UsedSessions ?? 0) / sourcePackage.TotalSessions.Value, 0, MidpointRounding.AwayFromZero)
            : Math.Round(sourcePackage.PriceAtPurchase * Math.Clamp(totalDays - remainingDays, 0, totalDays) / totalDays, 0, MidpointRounding.AwayFromZero);
        var remainingValue = Math.Max(0m, sourcePackage.PriceAtPurchase - usedValue);

        var newStartDate = transferDate;
        var activateImmediately = command.ActivateImmediately;
        if (command.SequentialPackageId.HasValue)
        {
            var seqPkg = await memberPackageRepository.GetByIdAndMemberIdAsync(command.SequentialPackageId.Value, command.TargetMemberId, cancellationToken);
            if (seqPkg is null ||
                seqPkg.PackageId != sourcePackage.PackageId ||
                (seqPkg.Status != MemberPackageStatus.Active && seqPkg.Status != MemberPackageStatus.Suspended))
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Validation("MemberPackage.InvalidSequentialPackage", "Hợp đồng nối tiếp phải thuộc hội viên nhận, cùng gói tập và đang còn hiệu lực hoặc đang bảo lưu."));
            }
            newStartDate = seqPkg.EndDate.AddDays(1);
            activateImmediately = false;
        }
        var newEndDate = newStartDate.AddDays(remainingDays);

        var feeBase = Math.Max(0m, command.TransferFee ?? 0m);
        var (_, vatAmount, totalAmount) = VatPricingHelper.Calculate(feeBase, command.ApplyVat, command.VatPercent, command.PriceIncludesVat);
        var package = await packageRepository.GetByIdAsync(sourcePackage.PackageId, cancellationToken);
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var isOnlineGateway = totalAmount > 0 && PaymentGatewayHelper.IsOnlineGateway(command.PaymentMethod);
        PaymentGatewayInfoDto? paymentInfo = null;
        Invoice? invoice = null;
        Payment? payment = null;

        if (totalAmount > 0)
        {
            var payerMemberId = feePayer == "SENDER" ? command.SourceMemberId : command.TargetMemberId;
            var payerDetail = await memberRepository.GetMemberDetailByIdAsync(payerMemberId, cancellationToken);
            var customerName = payerDetail?.FullName ?? payerMemberId.ToString()[..8];
            var customerPhone = payerDetail?.PhoneNumber;
            var nowUtc = DateTime.UtcNow;
            var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(DateOnly.FromDateTime(nowUtc.AddHours(7)), cancellationToken);
            var referenceType = InvoiceReferenceType.PackageTransfer;

            if (isOnlineGateway)
            {
                var orderCode = OrderCodeGenerator.NextOrderCode();
                var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                    new CreatePaymentRequest(
                        OrderCode: orderCode,
                        Amount: totalAmount,
                        Description: $"Sang nhuong {ticketCode}",
                        BuyerName: customerName,
                        BuyerEmail: payerDetail?.Email,
                        BuyerPhone: customerPhone),
                    cancellationToken);

                if (!gatewayResult.IsSuccess)
                    return Result.Failure<MemberPackageDetailDto>(gatewayResult.Error);

                invoice = Invoice.Create(invoiceNumber, referenceType, sourcePackage.Id, totalAmount, totalAmount, payerMemberId, customerName, customerPhone, command.SalesEmployeeId ?? currentUserId, description: $"Phí sang nhượng hợp đồng - Phiếu {ticketCode}");
                payment = Payment.Create(invoice.Id, PaymentMethodType.VietQr, totalAmount, orderCode.ToString(), currentUserId, null, gatewayResult.Value.ExpiresAt);
                paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, totalAmount);
            }
            else
            {
                invoice = Invoice.CreatePaid(invoiceNumber, referenceType, sourcePackage.Id, totalAmount, totalAmount, nowUtc, payerMemberId, customerName, customerPhone, command.SalesEmployeeId ?? currentUserId, description: $"Phí sang nhượng hợp đồng - Phiếu {ticketCode}");
                payment = Payment.CreateSuccess(invoice.Id, PaymentMethodType.Cash, totalAmount, nowUtc, $"PAY-{invoiceNumber}", currentUserId);
            }
        }

        sourcePackage.TransferTo(command.TargetMemberId, totalAmount, feePayer, ticketCode, command.Note);

        var pendingSourceFreezes = (await freezeHistoryRepository.GetAllAsync(cancellationToken))
            .Where(f => f.MemberPackageId == sourcePackage.Id &&
                 (f.Status == FreezeTicketStatus.Scheduled || f.Status == FreezeTicketStatus.PendingPayment))
            .ToList();
        foreach (var freezeTicket in pendingSourceFreezes)
        {
            freezeTicket.Cancel("Hợp đồng đã được sang nhượng", currentUserService.Email ?? "System");
        }

        var newPackage = MemberPackage.Create(
            command.TargetMemberId,
            sourcePackage.PackageId,
            transferredDebt,
            newStartDate,
            newEndDate,
            sourcePackage.RemainingCheckins,
            registeredBy: currentUserId,
            totalSessions: sourcePackage.TotalSessions,
            trainerId: sourcePackage.TrainerId);

        newPackage.SetContractMetadata(
            newContractNumber,
            transferDate,
            0m,
            0m,
            0,
            0,
            command.SalesEmployeeId ?? sourcePackage.SalesEmployeeId,
            null,
            sourcePackage.Terms,
            command.Note);

        if (activateImmediately)
        {
            newPackage.Activate();
        }
        else
        {
            newPackage.SetExpectedStartDate(newStartDate, "PENDING");
        }

        var transferHistory = MemberPackageTransferHistory.Create(
            ticketCode,
            sourcePackage.Id,
            newPackage.Id,
            command.SequentialPackageId,
            command.SourceMemberId,
            command.TargetMemberId,
            transferDate,
            newContractNumber,
            remainingDays,
            sourcePackage.RemainingCheckins,
            sourcePaid,
            usedValue,
            remainingValue,
            transferredDebt,
            newStartDate,
            newEndDate,
            feeBase,
            feePayer,
            command.ApplyVat,
            command.VatPercent,
            vatAmount,
            command.PriceIncludesVat,
            totalAmount,
            isOnlineGateway ? 0m : (command.PaidAmount ?? totalAmount),
            command.PaymentMethod ?? PaymentMethodType.Cash,
            invoice?.Id,
            command.SalesEmployeeId ?? currentUserId,
            activateImmediately,
            command.Reason,
            command.Note,
            isOnlineGateway ? TransferTicketStatus.PendingPayment : TransferTicketStatus.AutoApproved,
            currentUserService.Email);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (invoice is not null) await invoiceRepository.AddAsync(invoice, cancellationToken);
            if (payment is not null) await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await memberPackageRepository.AddAsync(newPackage, cancellationToken);
            await transferHistoryRepository.AddAsync(transferHistory, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        return Result.Success(new MemberPackageDetailDto
        {
            Id = newPackage.Id,
            PackageId = newPackage.PackageId,
            PackageName = package?.Name ?? string.Empty,
            PackageCode = package?.PackageCode ?? string.Empty,
            Status = newPackage.Status,
            StartDate = newPackage.StartDate.ToString("yyyy-MM-dd"),
            EndDate = newPackage.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = newPackage.TotalSessions,
            UsedSessions = newPackage.UsedSessions,
            RemainingSessions = newPackage.RemainingCheckins,
            Price = newPackage.PriceAtPurchase,
            ContractNumber = newContractNumber,
            TransferFee = totalAmount,
            FeePayer = feePayer,
            LastTicketCode = ticketCode,
            Note = command.Note,
            CreatedDate = newPackage.CreatedDate,
            PaymentInfo = paymentInfo
        });
    }
}
