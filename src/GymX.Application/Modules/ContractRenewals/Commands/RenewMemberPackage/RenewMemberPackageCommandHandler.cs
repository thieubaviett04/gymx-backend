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

namespace GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;

public sealed class RenewMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IInvoiceRepository invoiceRepository,
    IContractRenewalRepository renewalHistoryRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IEmployeeRepository? employeeRepository = null,
    IElectronicContractRepository? electronicContractRepository = null)
    : IRequestHandler<RenewMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        RenewMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.NotFound);
        }

        if (member.MemberStatus != MemberStatus.Active)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.StatusRestricted);
        }

        MemberPackage? memberPackage = null;
        if (command.PackageId.HasValue)
        {
            memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(command.PackageId.Value, member.Id, cancellationToken);
        }

        memberPackage ??= await memberPackageRepository.GetActiveByMemberIdAsync(member.Id, cancellationToken);

        if (memberPackage is null)
        {
            var packages = await memberPackageRepository.GetPackagesByMemberIdAsync(member.Id, cancellationToken);
            var latest = packages.FirstOrDefault();
            if (latest is null)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.NotFound(MemberPackageErrors.NotFound.Code, "Hội viên chưa có gói tập nào để gia hạn."));
            }

            memberPackage = await memberPackageRepository.GetByIdAsync(latest.Id, cancellationToken);
        }

        if (memberPackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        if (memberPackage.Status == MemberPackageStatus.Locked)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.LockedByViolation);
        }

        if (memberPackage.Status == MemberPackageStatus.PendingSignature ||
            memberPackage.Status == MemberPackageStatus.PendingPayment ||
            memberPackage.Status == MemberPackageStatus.Cancelled ||
            memberPackage.Status == MemberPackageStatus.TransferredOut)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotRenewPendingOrInactive);
        }

        if (electronicContractRepository is not null)
        {
            var hasUnsignedContract = await electronicContractRepository.HasUnsignedRegistrationContractAsync(
                memberPackage.Id,
                cancellationToken);
            if (hasUnsignedContract)
            {
                return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.CannotRenewPendingOrInactive);
            }
        }

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);
        var durationDays = package?.DurationDays > 0
            ? package.DurationDays
            : (package?.DurationMonths > 0 ? package.DurationMonths * 30 : 30);

        var extensionMonths = Math.Max(0, command.ExtensionMonths ?? 0);
        var extensionDays = command.ExtensionDays.HasValue
            ? Math.Max(0, command.ExtensionDays.Value)
            : (extensionMonths > 0 ? 0 : durationDays);

        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var isFromToday = string.Equals(command.RenewalType, "FROM_TODAY", StringComparison.OrdinalIgnoreCase);
        var baseDate = isFromToday
            ? today
            : (memberPackage.EndDate > today ? memberPackage.EndDate : today);
        var newEndDate = command.NewEndDate ?? baseDate.AddMonths(extensionMonths).AddDays(extensionDays);

        var discountByPercent = Math.Round(command.Price * (Math.Clamp(command.DiscountPercent, 0m, 100m) / 100m), 0);
        var baseAfterDiscount = Math.Max(0m, command.Price - discountByPercent - Math.Max(0m, command.DiscountAmount));
        var vatPricing = VatPricing.Calculate(
            baseAfterDiscount,
            command.ApplyVat,
            command.VatPercent,
            command.PriceIncludesVat);
        var (preVatRenewal, vatAmount, effectivePrice) = (vatPricing.PreVatAmount, vatPricing.VatAmount, vatPricing.TotalWithVat);

        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? await renewalHistoryRepository.GenerateNextRenewalTicketCodeAsync(today, cancellationToken)
            : command.TicketCode;

        var existingCount = await renewalHistoryRepository.CountByPackageIdAsync(
            memberPackage.Id,
            cancellationToken);
        var renewalNumber = existingCount + 1;
        var previousStartDate = memberPackage.StartDate;
        var previousEndDate = memberPackage.EndDate;
        var previousStatus = memberPackage.Status;
        var newStartDate = isFromToday ? today : memberPackage.StartDate;
        var extensionDate = command.ExtensionDate ?? today;
        if (extensionDate < today)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.PastExtensionDateNotAllowed);
        }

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
        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(member.Id, cancellationToken);
        var customerName = memberDetail?.FullName ?? member.MemberCode;
        var customerPhone = memberDetail?.PhoneNumber ?? member.EmergencyContactPhone;

        var nowUtc = DateTime.UtcNow;
        var invoiceDate = DateOnly.FromDateTime(nowUtc.AddHours(7));
        const string referenceType = InvoiceReferenceType.PackageRenewal;

        var isOnlineGateway = effectivePrice > 0m && PaymentGatewayHelper.IsOnlineGateway(command.PaymentMethod);
        PaymentGatewayInfoDto? paymentInfo = null;
        string? invoiceNumber = null;
        Invoice? invoice = null;
        Payment? payment = null;

        if (effectivePrice > 0m)
        {
            invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(invoiceDate, cancellationToken);

            if (isOnlineGateway)
            {
                var orderCode = OrderCodeGenerator.NextOrderCode();
                var packageCode = package?.PackageCode ?? "PKG";
                var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                    new CreatePaymentRequest(
                        OrderCode: orderCode,
                        Amount: effectivePrice,
                        Description: $"Gia han {packageCode}",
                        BuyerName: customerName,
                        BuyerEmail: memberDetail?.Email,
                        BuyerPhone: customerPhone),
                    cancellationToken);

                if (!gatewayResult.IsSuccess)
                {
                    return Result.Failure<MemberPackageDetailDto>(gatewayResult.Error);
                }

                invoice = Invoice.Create(
                    invoiceNumber,
                    referenceType,
                    memberPackage.Id,
                    preVatRenewal,
                    effectivePrice,
                    member.Id,
                    customerName,
                    customerPhone,
                    effectiveSalesUserId,
                    description: $"Gia hạn gói {package?.Name ?? "hội viên"} - Phiếu {ticketCode}");

                var payloadJson = JsonSerializer.Serialize(
                    new PackageRenewalPaymentPayload(newEndDate, command.AdditionalSessions, effectivePrice));

                payment = Payment.Create(
                    invoice.Id,
                    PaymentMethodType.VietQr,
                    effectivePrice,
                    orderCode.ToString(),
                    effectiveSalesUserId,
                    payloadJson,
                    gatewayResult.Value.ExpiresAt);

                paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, effectivePrice);
            }
            else
            {
                invoice = Invoice.CreatePaid(
                    invoiceNumber,
                    referenceType,
                    memberPackage.Id,
                    preVatRenewal,
                    effectivePrice,
                    nowUtc,
                    member.Id,
                    customerName,
                    customerPhone,
                    effectiveSalesUserId,
                    description: $"Gia hạn gói {package?.Name ?? "hội viên"} - Phiếu {ticketCode}");

                payment = Payment.CreateSuccess(
                    invoice.Id,
                    PaymentMethodType.Cash,
                    effectivePrice,
                    nowUtc,
                    $"PAY-{invoiceNumber}",
                    effectiveSalesUserId);
            }
        }

        if (!isOnlineGateway)
        {
            if (command.ActivateImmediately)
            {
                memberPackage.Renew(newEndDate, command.AdditionalSessions, preVatRenewal, vatAmount);
            }
            memberPackage.RecordRenewalMetadata(ticketCode, command.Note);
        }

        var ticketStatus = isOnlineGateway
            ? RenewalTicketStatus.PendingPayment
            : (command.ActivateImmediately ? RenewalTicketStatus.Active : RenewalTicketStatus.Scheduled);

        var renewalHistory = MemberPackageRenewalHistory.Create(
            ticketCode,
            memberPackage.Id,
            member.Id,
            renewalNumber,
            isFromToday ? "FROM_TODAY" : "FROM_OLD_EXPIRY",
            extensionDate,
            previousStartDate,
            newStartDate,
            previousEndDate,
            newEndDate,
            extensionMonths,
            extensionDays,
            command.AdditionalSessions ?? 0,
            command.Price,
            command.DiscountPercent,
            command.DiscountAmount,
            command.ApplyVat,
            command.VatPercent,
            vatAmount,
            command.PriceIncludesVat,
            effectivePrice,
            isOnlineGateway ? 0m : (command.PaidAmount ?? effectivePrice),
            command.PaymentMethod ?? PaymentMethodType.Cash,
            invoice?.Id,
            effectiveSalesUserId,
            invoiceNumber,
            command.Note,
            previousStatus,
            ticketStatus,
            createdByName);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (invoice is not null) await invoiceRepository.AddAsync(invoice, cancellationToken);
            if (payment is not null) await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await renewalHistoryRepository.AddAsync(renewalHistory, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var packageDisplay = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" - {NotificationFormatter.PackageLabel(package.Name)}";
        var contractDisplay = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? string.Empty : $" ({memberPackage.ContractNumber})";
        await notificationService.NotifyActivityAsync(
            "Gia hạn hợp đồng",
            $"đã lập phiếu gia hạn {ticketCode}{packageDisplay}{contractDisplay}.",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        if (dto is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        dto.TicketId = renewalHistory.Id;
        dto.LastTicketCode = ticketCode;
        dto.PaymentInfo = paymentInfo;
        return Result.Success(dto);
    }
}
