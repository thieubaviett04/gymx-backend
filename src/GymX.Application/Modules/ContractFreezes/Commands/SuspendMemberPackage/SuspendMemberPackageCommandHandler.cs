using System.Text.Json;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.SuspendMemberPackage;

public sealed class SuspendMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IInvoiceRepository invoiceRepository,
    IContractFreezeRepository freezeHistoryRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IEmployeeRepository? employeeRepository = null,
    IDateTimeProvider? dateTimeProvider = null)
    : IRequestHandler<SuspendMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        SuspendMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.MemberId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);

        if (memberPackage.Status != MemberPackageStatus.Active)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotActive);

        var nowUtc = dateTimeProvider?.UtcNow ?? DateTime.UtcNow;
        var vnToday = dateTimeProvider?.TodayVietnam ?? DateOnly.FromDateTime(nowUtc.AddHours(7));
        var freezeStartDate = command.FreezeStartDate ?? vnToday;
        if (freezeStartDate < vnToday)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.PastFreezeDateNotAllowed);

        var (resumeDate, freezeDays) = MemberPackageFreezeHistory.CalculateSchedule(
            freezeStartDate, command.ResumeDate, command.FreezeMonths, command.FreezeDays);

        var actor = employeeRepository is not null
            ? await employeeRepository.ResolveActorAsync(command.SalesEmployeeId, currentUserService.UserId, currentUserService.Email, cancellationToken)
            : (command.SalesEmployeeId ?? (Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null), currentUserService.Email ?? ElectronicContractDefaults.SystemActorName);
        if (actor is null)
            return Result.Failure<MemberPackageDetailDto>(EmployeeErrors.PerformerNotFound);

        var (effectiveSalesUserId, createdByName) = actor.Value;
        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? await freezeHistoryRepository.GenerateNextFreezeTicketCodeAsync(vnToday, cancellationToken)
            : command.TicketCode;

        var (feeBase, vatPricing) = MemberPackageFreezeHistory.CalculateFeePricing(
            command.FreezeFee, command.ApplyVat, command.VatPercent, command.PriceIncludesVat);
        var totalAmount = vatPricing.TotalWithVat;
        var isOnlineGateway = totalAmount > 0 && PaymentMethodType.IsOnlineGateway(command.PaymentMethod);
        var shouldActivateNow = command.ActivateImmediately && !isOnlineGateway && freezeStartDate <= vnToday;
        var addedExtensionDays = shouldActivateNow ? freezeDays : 0;
        var ticketStatus = isOnlineGateway
            ? FreezeTicketStatus.PendingPayment
            : (shouldActivateNow ? FreezeTicketStatus.Active : FreezeTicketStatus.Scheduled);
        Guid? pendingFreezeTicketId = isOnlineGateway ? Guid.NewGuid() : null;

        PaymentGatewayInfoDto? paymentInfo = null;
        Invoice? invoice = null;
        Payment? payment = null;

        if (totalAmount > 0)
        {
            var memberDetail = await memberRepository.GetMemberDetailByIdAsync(command.MemberId, cancellationToken);
            var customerName = memberDetail?.FullName ?? command.MemberId.ToString()[..8];
            var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(vnToday, cancellationToken);

            if (isOnlineGateway)
            {
                var orderCode = OrderCodeGenerator.NextOrderCode();
                var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                    new CreatePaymentRequest(orderCode, totalAmount, $"Bao luu {ticketCode}", customerName, memberDetail?.Email, memberDetail?.PhoneNumber),
                    cancellationToken);
                if (!gatewayResult.IsSuccess)
                    return Result.Failure<MemberPackageDetailDto>(gatewayResult.Error);

                var freezePayload = JsonSerializer.Serialize(new PackageFreezePaymentPayload(pendingFreezeTicketId!.Value, command.ActivateImmediately));
                invoice = Invoice.Create(invoiceNumber, InvoiceReferenceType.PackageFreeze, memberPackage.Id, vatPricing.PreVatAmount, totalAmount, command.MemberId, customerName, memberDetail?.PhoneNumber, effectiveSalesUserId, description: $"Phí bảo lưu hợp đồng - Phiếu {ticketCode}");
                payment = Payment.Create(invoice.Id, PaymentMethodType.VietQr, totalAmount, orderCode.ToString(), effectiveSalesUserId, freezePayload, gatewayResult.Value.ExpiresAt);
                paymentInfo = PaymentGatewayInfoDto.FromGateway(gatewayResult.Value, invoice, totalAmount);
            }
            else
            {
                invoice = Invoice.CreatePaid(invoiceNumber, InvoiceReferenceType.PackageFreeze, memberPackage.Id, vatPricing.PreVatAmount, totalAmount, nowUtc, command.MemberId, customerName, memberDetail?.PhoneNumber, effectiveSalesUserId, description: $"Phí bảo lưu hợp đồng - Phiếu {ticketCode}");
                payment = Payment.CreateSuccess(invoice.Id, PaymentMethodType.Cash, totalAmount, nowUtc, $"PAY-{invoiceNumber}", effectiveSalesUserId);
            }
        }

        if (shouldActivateNow)
        {
            memberPackage.Suspend(resumeDate, command.Reason, freezeStartDate, totalAmount, ticketCode, command.Note);
            memberPackage.AdjustDatesForFreeze(addedExtensionDays);
        }

        var existingCount = await freezeHistoryRepository.CountByPackageIdAsync(memberPackage.Id, cancellationToken);
        var freezeHistory = MemberPackageFreezeHistory.Create(
            ticketCode, memberPackage.Id, memberPackage.MemberId, existingCount + 1,
            freezeStartDate, resumeDate, command.FreezeMonths, freezeDays, addedExtensionDays,
            feeBase, command.ApplyVat, command.VatPercent, vatPricing.VatAmount, command.PriceIncludesVat,
            totalAmount, isOnlineGateway ? 0m : (command.PaidAmount ?? totalAmount),
            command.PaymentMethod ?? PaymentMethodType.Cash, invoice?.Id, effectiveSalesUserId,
            invoice?.InvoiceNumber, command.Reason, command.Note, ticketStatus, createdByName);

        if (pendingFreezeTicketId.HasValue)
            freezeHistory.Id = pendingFreezeTicketId.Value;

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (invoice is not null) await invoiceRepository.AddAsync(invoice, cancellationToken);
            if (payment is not null) await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await freezeHistoryRepository.AddAsync(freezeHistory, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);
        var packageDisplay = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" - {NotificationFormatter.PackageLabel(package.Name)}";
        await notificationService.NotifyActivityAsync(
            "Bảo lưu hợp đồng",
            $"đã lập phiếu bảo lưu {ticketCode}{packageDisplay} ({freezeStartDate:dd/MM/yyyy} - {resumeDate:dd/MM/yyyy}).",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        if (dto is null)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);

        dto.FrozenDays = memberPackage.Status == MemberPackageStatus.Suspended ? freezeDays : null;
        dto.FreezeFee = totalAmount;
        dto.TicketId = freezeHistory.Id;
        dto.LastTicketCode = ticketCode;
        dto.PaymentInfo = paymentInfo;
        return Result.Success(dto);
    }
}
