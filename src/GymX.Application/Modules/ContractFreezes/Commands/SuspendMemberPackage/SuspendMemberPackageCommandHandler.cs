using System.Text.Json;
using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Contracts;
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
    IEmployeeRepository? employeeRepository = null)
    : IRequestHandler<SuspendMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        SuspendMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.MemberId, cancellationToken);

        if (memberPackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        if (memberPackage.Status != MemberPackageStatus.Active)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict(MemberPackageErrors.NotActive.Code, "Chỉ có thể bảo lưu gói tập đang trong trạng thái hiệu lực."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var freezeStartDate = command.FreezeStartDate ?? vnToday;
        if (freezeStartDate < vnToday)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.PastFreezeDateNotAllowed);
        }

        var resumeDate = command.ResumeDate
            ?? (command.FreezeMonths > 0
                ? freezeStartDate.AddMonths(command.FreezeMonths).AddDays(Math.Max(0, command.FreezeDays))
                : freezeStartDate.AddDays(Math.Max(1, command.FreezeDays)));
        var freezeDays = Math.Max(1, resumeDate.DayNumber - freezeStartDate.DayNumber);

        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? await freezeHistoryRepository.GenerateNextFreezeTicketCodeAsync(vnToday, cancellationToken)
            : command.TicketCode;

        var feeBase = Math.Max(0m, command.FreezeFee ?? 0m);
        var vatPricing = VatPricing.Calculate(
            feeBase,
            command.ApplyVat,
            command.VatPercent,
            command.PriceIncludesVat);
        var (vatAmount, totalAmount) = (vatPricing.VatAmount, vatPricing.TotalWithVat);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var effectiveSalesUserId = command.SalesEmployeeId ?? currentUserId;
        var createdByName = currentUserService.Email;
        if (command.SalesEmployeeId.HasValue && employeeRepository is not null)
        {
            var performer = await employeeRepository.ResolvePerformerAsync(command.SalesEmployeeId.Value, cancellationToken);
            if (performer is null)
            {
                return Result.Failure<MemberPackageDetailDto>(EmployeeErrors.PerformerNotFound);
            }
            effectiveSalesUserId = performer.Value.UserId;
            createdByName = performer.Value.FullName;
        }
        else if (currentUserId.HasValue && employeeRepository is not null)
        {
            var currentPerformer = await employeeRepository.ResolvePerformerAsync(currentUserId.Value, cancellationToken);
            if (currentPerformer is not null)
            {
                createdByName = currentPerformer.Value.FullName;
            }
        }
        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(command.MemberId, cancellationToken);
        var customerName = memberDetail?.FullName ?? command.MemberId.ToString()[..8];
        var customerPhone = memberDetail?.PhoneNumber;

        var isOnlineGateway = totalAmount > 0 && PaymentGatewayHelper.IsOnlineGateway(command.PaymentMethod);
        PaymentGatewayInfoDto? paymentInfo = null;
        Invoice? invoice = null;
        Payment? payment = null;

        var existingCount = await freezeHistoryRepository.CountByPackageIdAsync(
            memberPackage.Id,
            cancellationToken);
        var shouldActivateNow = command.ActivateImmediately && !isOnlineGateway && freezeStartDate <= vnToday;
        var addedExtensionDays = shouldActivateNow ? freezeDays : 0;

        string ticketStatus;
        if (isOnlineGateway)
            ticketStatus = FreezeTicketStatus.PendingPayment;
        else if (shouldActivateNow)
            ticketStatus = FreezeTicketStatus.Active;
        else
            ticketStatus = FreezeTicketStatus.Scheduled;

        Guid? pendingFreezeTicketId = isOnlineGateway ? Guid.NewGuid() : null;

        if (totalAmount > 0)
        {
            var nowUtc = DateTime.UtcNow;
            var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(DateOnly.FromDateTime(nowUtc.AddHours(7)), cancellationToken);
            const string referenceType = InvoiceReferenceType.PackageFreeze;

            if (isOnlineGateway)
            {
                var orderCode = OrderCodeGenerator.NextOrderCode();
                var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                    new CreatePaymentRequest(
                        OrderCode: orderCode,
                        Amount: totalAmount,
                        Description: $"Bao luu {ticketCode}",
                        BuyerName: customerName,
                        BuyerEmail: memberDetail?.Email,
                        BuyerPhone: customerPhone),
                    cancellationToken);

                if (!gatewayResult.IsSuccess)
                    return Result.Failure<MemberPackageDetailDto>(gatewayResult.Error);

                var freezePayload = JsonSerializer.Serialize(new PackageFreezePaymentPayload(
                    pendingFreezeTicketId!.Value,
                    command.ActivateImmediately));

                invoice = Invoice.Create(invoiceNumber, referenceType, memberPackage.Id, vatPricing.PreVatAmount, totalAmount, command.MemberId, customerName, customerPhone, effectiveSalesUserId, description: $"Phí bảo lưu hợp đồng - Phiếu {ticketCode}");
                payment = Payment.Create(invoice.Id, PaymentMethodType.VietQr, totalAmount, orderCode.ToString(), effectiveSalesUserId, freezePayload, gatewayResult.Value.ExpiresAt);
                paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, totalAmount);
            }
            else
            {
                invoice = Invoice.CreatePaid(invoiceNumber, referenceType, memberPackage.Id, vatPricing.PreVatAmount, totalAmount, nowUtc, command.MemberId, customerName, customerPhone, effectiveSalesUserId, description: $"Phí bảo lưu hợp đồng - Phiếu {ticketCode}");
                payment = Payment.CreateSuccess(invoice.Id, PaymentMethodType.Cash, totalAmount, nowUtc, $"PAY-{invoiceNumber}", effectiveSalesUserId);
            }
        }

        if (shouldActivateNow)
        {
            memberPackage.Suspend(resumeDate, command.Reason, freezeStartDate, totalAmount, ticketCode, command.Note);
            memberPackage.AdjustDatesForFreeze(addedExtensionDays);
        }

        var freezeHistory = MemberPackageFreezeHistory.Create(
            ticketCode,
            memberPackage.Id,
            memberPackage.MemberId,
            existingCount + 1,
            freezeStartDate,
            resumeDate,
            command.FreezeMonths,
            freezeDays,
            addedExtensionDays,
            feeBase,
            command.ApplyVat,
            command.VatPercent,
            vatAmount,
            command.PriceIncludesVat,
            totalAmount,
            isOnlineGateway ? 0m : (command.PaidAmount ?? totalAmount),
            command.PaymentMethod ?? PaymentMethodType.Cash,
            invoice?.Id,
            effectiveSalesUserId,
            invoice?.InvoiceNumber,
            command.Reason,
            command.Note,
            ticketStatus,
            createdByName);

        if (pendingFreezeTicketId.HasValue)
        {
            freezeHistory.Id = pendingFreezeTicketId.Value;
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (invoice is not null) await invoiceRepository.AddAsync(invoice, cancellationToken);
            if (payment is not null) await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await freezeHistoryRepository.AddAsync(freezeHistory, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var packageDisplay = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" - {NotificationFormatter.PackageLabel(package.Name)}";
        await notificationService.NotifyActivityAsync(
            "Bảo lưu hợp đồng",
            $"đã lập phiếu bảo lưu {ticketCode}{packageDisplay} ({freezeStartDate:dd/MM/yyyy} - {resumeDate:dd/MM/yyyy}).",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        if (dto is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        dto.FrozenDays = memberPackage.Status == MemberPackageStatus.Suspended ? freezeDays : null;
        dto.FreezeFee = totalAmount;
        dto.TicketId = freezeHistory.Id;
        dto.LastTicketCode = ticketCode;
        dto.PaymentInfo = paymentInfo;
        return Result.Success(dto);
    }
}
