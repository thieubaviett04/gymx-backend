using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.PayMemberPackage;

public sealed class PayMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IInvoiceRepository invoiceRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository? electronicContractRepository = null)
    : IRequestHandler<PayMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(PayMemberPackageCommand command, CancellationToken cancellationToken)
    {
        var mp = await memberPackageRepository.GetByIdAndMemberIdAsync(command.PackageId, command.MemberId, cancellationToken);
        if (mp is null)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);

        if (mp.Status == MemberPackageStatus.PendingSignature)
        {
            return Result.Failure<MemberPackageDetailDto>(ElectronicContractErrors.SignatureRequiredBeforePayment);
        }

        if (electronicContractRepository is not null)
        {
            var hasUnsignedContract = await electronicContractRepository.HasUnsignedRegistrationContractAsync(mp.Id, cancellationToken);
            if (hasUnsignedContract)
            {
                return Result.Failure<MemberPackageDetailDto>(ElectronicContractErrors.SignatureRequiredBeforePayment);
            }
        }

        var package = await packageRepository.GetByIdAsync(mp.PackageId, cancellationToken);
        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(command.MemberId, cancellationToken);
        var customerName = memberDetail?.FullName ?? mp.MemberId.ToString()[..8];
        var customerPhone = memberDetail?.PhoneNumber;
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;

        var invoices = await invoiceRepository.GetByReferenceIdAsync(mp.Id, cancellationToken);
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

        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(mp.Id, cancellationToken);
        if (dto is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        dto.PaymentInfo = paymentInfo;
        return Result.Success(dto);
    }
}
