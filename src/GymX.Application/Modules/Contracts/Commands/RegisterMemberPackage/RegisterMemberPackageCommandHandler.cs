using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.RegisterMemberPackage;

public sealed class RegisterMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IInvoiceRepository invoiceRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    ITrainerRepository? trainerRepository = null,
    IEmployeeRepository? employeeRepository = null,
    IElectronicContractWorkflowService? electronicContractWorkflowService = null)
    : IRequestHandler<RegisterMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        RegisterMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null || member.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.NotFound);
        }

        if (member.MemberStatus == MemberStatus.Inactive)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.AccountLocked);
        }

        if (member.MemberStatus == MemberStatus.Suspended)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.AccountSuspended);
        }

        var package = await packageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (package is null || package.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(PackageErrors.NotFound);
        }

        var utcToday = DateOnly.FromDateTime(DateTime.UtcNow);
        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var minToday = utcToday < vnToday ? utcToday : vnToday;

        if (command.StartDate < minToday)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.InvalidStartDate);
        }

        var durationDays = package.DurationDays > 0
            ? package.DurationDays
            : (package.DurationMonths > 0 ? package.DurationMonths * 30 : 30);
        var endDate = command.StartDate
            .AddMonths(Math.Max(0, command.BonusMonths))
            .AddDays(durationDays + Math.Max(0, command.BonusDays));

        Trainer? trainer = null;
        if (command.TrainerId.HasValue && trainerRepository is not null)
        {
            trainer = await trainerRepository.GetByIdAsync(command.TrainerId.Value, cancellationToken);
            if (trainer is null)
            {
                return Result.Failure<MemberPackageDetailDto>(TrainerErrors.NotFound);
            }
        }

        if (package.TotalSessions is > 0 && trainer is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.TrainerRequired);
        }

        var basePrice = package.TotalSessions is > 0 && trainer is not null && trainer.PricePerSession > 0
            ? package.TotalSessions.Value * trainer.PricePerSession
            : (command.Price ?? package.Price);
        var discountByPercent = Math.Round(basePrice * (Math.Clamp(command.DiscountPercent, 0m, 100m) / 100m), 0);
        var effectivePrice = Math.Max(0m, basePrice - discountByPercent - Math.Max(0m, command.DiscountAmount));
        var vatPercent = command.ApplyVat ? (command.VatPercent > 0m ? command.VatPercent : 10m) : 0m;
        var vatPricing = VatPricing.Calculate(effectivePrice, command.ApplyVat, vatPercent, priceIncludesVat: false);
        var vatAmount = vatPricing.VatAmount;
        var finalTotalAmount = vatPricing.TotalWithVat;
        var packageSessions = package.TotalSessions is > 0 ? package.TotalSessions.Value : 0;
        var bonusSessions = Math.Max(0, command.BonusSessions);
        var combinedSessions = packageSessions + bonusSessions;
        int? initialTotalSessions = combinedSessions > 0 ? combinedSessions : null;

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        Guid? resolvedCreatorUserId = command.CreatorEmployeeId;
        if (command.CreatorEmployeeId.HasValue && employeeRepository is not null)
        {
            var resolvedCreator = await employeeRepository.ResolvePerformerAsync(command.CreatorEmployeeId.Value, cancellationToken);
            if (resolvedCreator is null)
            {
                return Result.Failure<MemberPackageDetailDto>(EmployeeErrors.PerformerNotFound);
            }
            resolvedCreatorUserId = resolvedCreator.Value.UserId;
        }

        Guid? resolvedSalesUserId = command.SalesEmployeeId;
        if (command.SalesEmployeeId.HasValue && employeeRepository is not null)
        {
            var resolvedSales = await employeeRepository.ResolvePerformerAsync(command.SalesEmployeeId.Value, cancellationToken);
            if (resolvedSales is null)
            {
                return Result.Failure<MemberPackageDetailDto>(EmployeeErrors.PerformerNotFound);
            }
            resolvedSalesUserId = resolvedSales.Value.UserId;
        }

        var creatorId = resolvedCreatorUserId ?? currentUserId;
        var salesId = resolvedSalesUserId ?? creatorId;

        var contractNumber = string.IsNullOrWhiteSpace(command.ContractNumber)
            ? await memberPackageRepository.GenerateNextContractNumberAsync(vnToday, cancellationToken)
            : command.ContractNumber;

        var memberPackage = MemberPackage.Create(
            member.Id,
            package.Id,
            effectivePrice,
            command.StartDate,
            endDate,
            initialTotalSessions,
            creatorId,
            totalSessions: initialTotalSessions,
            trainerId: command.TrainerId);

        memberPackage.SetContractMetadata(
            contractNumber,
            command.ContractDate ?? vnToday,
            Math.Clamp(command.DiscountPercent, 0m, 100m),
            Math.Max(0m, command.DiscountAmount),
            Math.Max(0, command.BonusMonths),
            Math.Max(0, command.BonusDays),
            salesId,
            command.RequireElectronicSignature ? null : command.CustomerSignedDate,
            command.Terms,
            command.Note);

        memberPackage.SetPricingExtras(
            command.CouponCode,
            command.PromotionName,
            bonusSessions,
            command.ApplyVat,
            vatPercent,
            vatAmount);

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(member.Id, cancellationToken);
        var customerName = memberDetail?.FullName ?? member.MemberCode;
        var customerPhone = memberDetail?.PhoneNumber ?? member.EmergencyContactPhone;

        if (command.RequireElectronicSignature && electronicContractWorkflowService is not null)
        {
            if (string.IsNullOrWhiteSpace(memberDetail?.Email))
            {
                return Result.Failure<MemberPackageDetailDto>(ElectronicContractErrors.MemberEmailRequired);
            }

            memberPackage.MarkPendingSignature();

            await unitOfWork.ExecuteInTransactionAsync(async () =>
            {
                await memberPackageRepository.AddAsync(memberPackage, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }, cancellationToken);

            var contractResult = await electronicContractWorkflowService.CreateForRegistrationAsync(
                memberPackage.Id,
                saveChangesAndNotify: true,
                cancellationToken);

            if (!contractResult.IsSuccess)
            {
                return Result.Failure<MemberPackageDetailDto>(contractResult.Error);
            }

            await notificationService.NotifyActivityAsync(
                "Khởi tạo hợp đồng chờ ký điện tử",
                $"đã tạo hợp đồng {memberPackage.ContractNumber ?? package.PackageCode} ({NotificationFormatter.PackageLabel(package.Name)}) và gửi Email mời hội viên ký điện tử.",
                NotificationType.Document,
                additionalRecipientUserIds: [member.UserId],
                cancellationToken: cancellationToken);

            var pendingSignatureDto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
            if (pendingSignatureDto is null)
            {
                return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
            }

            pendingSignatureDto.ElectronicContract = contractResult.Value;
            return Result.Success(pendingSignatureDto);
        }

        var nowUtc = DateTime.UtcNow;
        var invoiceDate = DateOnly.FromDateTime(nowUtc.AddHours(7));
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
                    Amount: finalTotalAmount,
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
                finalTotalAmount,
                member.Id,
                customerName,
                customerPhone,
                creatorId,
                description: $"Đăng ký gói {package.Name} ({contractNumber})");

            payment = Payment.Create(
                invoice.Id,
                PaymentMethodType.VietQr,
                finalTotalAmount,
                orderCode.ToString(),
                creatorId,
                expiresAt: gatewayResult.Value.ExpiresAt);

            paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, finalTotalAmount);
        }
        else
        {
            memberPackage.Activate();

            invoice = Invoice.CreatePaid(
                invoiceNumber,
                referenceType,
                memberPackage.Id,
                effectivePrice,
                finalTotalAmount,
                nowUtc,
                member.Id,
                customerName,
                customerPhone,
                creatorId,
                description: $"Đăng ký gói {package.Name} ({contractNumber})");

            payment = Payment.CreateSuccess(
                invoice.Id,
                PaymentMethodType.Cash,
                finalTotalAmount,
                nowUtc,
                $"PAY-{invoiceNumber}",
                creatorId);
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await memberPackageRepository.AddAsync(memberPackage, cancellationToken);
            await invoiceRepository.AddAsync(invoice, cancellationToken);
            await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Đăng ký gói tập mới",
            $"đã đăng ký {NotificationFormatter.PackageLabel(package.Name)} cho hợp đồng {memberPackage.ContractNumber ?? package.PackageCode} ({NotificationFormatter.Currency(memberPackage.PriceAtPurchase)}).",
            NotificationType.Payment,
            additionalRecipientUserIds: [member.UserId],
            cancellationToken: cancellationToken);

        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        if (dto is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        dto.PaymentInfo = paymentInfo;
        return Result.Success(dto);
    }
}
