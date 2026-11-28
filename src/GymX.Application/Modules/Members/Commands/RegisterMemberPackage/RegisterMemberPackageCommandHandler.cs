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
    IUnitOfWork unitOfWork,
    ITrainerRepository? trainerRepository = null)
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
        var endDate = command.StartDate
            .AddMonths(Math.Max(0, command.BonusMonths))
            .AddDays(durationDays + Math.Max(0, command.BonusDays));

        var basePrice = command.Price ?? package.Price;
        var discountByPercent = Math.Round(basePrice * (Math.Clamp(command.DiscountPercent, 0m, 100m) / 100m), 0);
        var effectivePrice = Math.Max(0m, basePrice - discountByPercent - Math.Max(0m, command.DiscountAmount));

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        if (command.TrainerId.HasValue && trainerRepository is not null)
        {
            var trainer = await trainerRepository.GetByIdAsync(command.TrainerId.Value, cancellationToken);
            if (trainer is null)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.NotFound("Trainer.NotFound", "Không tìm thấy huấn luyện viên (PT)."));
            }
        }

        var contractNumber = string.IsNullOrWhiteSpace(command.ContractNumber)
            ? $"HD-{vnToday:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
            : command.ContractNumber;

        var memberPackage = MemberPackage.Create(
            member.Id,
            package.Id,
            effectivePrice,
            command.StartDate,
            endDate,
            null,
            currentUserId,
            trainerId: command.TrainerId);

        memberPackage.SetContractMetadata(
            contractNumber,
            command.ContractDate ?? vnToday,
            Math.Clamp(command.DiscountPercent, 0m, 100m),
            Math.Max(0m, command.DiscountAmount),
            Math.Max(0, command.BonusMonths),
            Math.Max(0, command.BonusDays),
            command.SalesEmployeeId ?? currentUserId,
            command.CustomerSignedDate,
            command.Terms,
            command.Note);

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
            TrainerId = memberPackage.TrainerId,
            ContractNumber = memberPackage.ContractNumber,
            ContractDate = memberPackage.ContractDate?.ToString("yyyy-MM-dd"),
            DiscountPercent = memberPackage.DiscountPercent,
            DiscountAmount = memberPackage.DiscountAmount,
            BonusMonths = memberPackage.BonusMonths,
            BonusDays = memberPackage.BonusDays,
            SalesEmployeeId = memberPackage.SalesEmployeeId,
            CustomerSignedDate = memberPackage.CustomerSignedDate?.ToString("yyyy-MM-dd"),
            Terms = memberPackage.Terms,
            Note = memberPackage.NoteForAdmin,
            CreatedDate = memberPackage.CreatedDate,
            PaymentInfo = paymentInfo
        });
    }
}
