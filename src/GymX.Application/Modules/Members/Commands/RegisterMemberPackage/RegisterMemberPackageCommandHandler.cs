using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.RegisterMemberPackage;

public class RegisterMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IInvoiceRepository invoiceRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RegisterMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        RegisterMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("Member.NotFound", "Không tìm thấy hội viên."));
        }

        var package = await packageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (package is null || package.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("Package.NotFound", "Không tìm thấy gói tập."));
        }

        var utcToday = DateOnly.FromDateTime(DateTime.UtcNow);
        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var minToday = utcToday < vnToday ? utcToday : vnToday;

        if (command.StartDate < minToday)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation("MemberPackage.InvalidStartDate", "Ngày bắt đầu phải từ ngày hiện tại trở đi."));
        }

        var durationDays = package.DurationDays > 0
            ? package.DurationDays
            : (package.DurationMonths > 0 ? package.DurationMonths * 30 : 30);
        var endDate = command.StartDate.AddDays(durationDays);
        var effectivePrice = command.Price ?? package.Price;

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var memberPackage = MemberPackage.Create(
            member.Id,
            package.Id,
            effectivePrice,
            command.StartDate,
            endDate,
            null,
            currentUserId);

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(member.Id, cancellationToken);
        var customerName = memberDetail?.FullName ?? member.MemberCode;
        var customerPhone = memberDetail?.PhoneNumber ?? member.EmergencyContactPhone;

        var nowUtc = DateTime.UtcNow;
        var invoiceDate = DateOnly.FromDateTime(nowUtc);
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(invoiceDate, cancellationToken);
        var referenceType = await PaymentGatewayHelper.ResolvePackageReferenceTypeAsync(packageRepository, package, cancellationToken);

        var isOnlineGateway = PaymentGatewayHelper.IsOnlineGateway(command.PaymentMethod);
        PaymentGatewayInfoDto? paymentInfo = null;
        Invoice invoice;
        Payment payment;

        if (isOnlineGateway)
        {
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    OrderCode: orderCode,
                    Amount: effectivePrice,
                    Description: $"DK goi {package.PackageCode}",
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
                effectivePrice,
                effectivePrice,
                member.Id,
                customerName,
                customerPhone,
                currentUserId);

            payment = Payment.Create(
                invoice.Id,
                PaymentMethodType.VietQr,
                effectivePrice,
                orderCode.ToString(),
                currentUserId,
                expiresAt: gatewayResult.Value.ExpiresAt);

            paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, effectivePrice);
        }
        else
        {
            memberPackage.Activate();

            invoice = Invoice.CreatePaid(
                invoiceNumber,
                referenceType,
                memberPackage.Id,
                effectivePrice,
                effectivePrice,
                nowUtc,
                member.Id,
                customerName,
                customerPhone,
                currentUserId);

            payment = Payment.CreateSuccess(
                invoice.Id,
                PaymentMethodType.Cash,
                effectivePrice,
                nowUtc,
                $"PAY-{invoiceNumber}",
                currentUserId);
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await memberPackageRepository.AddAsync(memberPackage, cancellationToken);
            await invoiceRepository.AddAsync(invoice, cancellationToken);
            await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        return Result.Success(new MemberPackageDetailDto
        {
            Id = memberPackage.Id,
            PackageId = memberPackage.PackageId,
            PackageName = package.Name,
            PackageCode = package.PackageCode,
            Status = memberPackage.Status,
            StartDate = memberPackage.StartDate.ToString("yyyy-MM-dd"),
            EndDate = memberPackage.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = memberPackage.TotalSessions,
            UsedSessions = memberPackage.UsedSessions,
            RemainingSessions = memberPackage.RemainingCheckins,
            Price = memberPackage.PriceAtPurchase,
            CreatedDate = memberPackage.CreatedDate,
            PaymentInfo = paymentInfo
        });
    }
}
