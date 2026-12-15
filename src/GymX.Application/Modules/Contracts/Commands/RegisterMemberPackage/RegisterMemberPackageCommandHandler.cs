using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ElectronicContracts.Commands.SendSigningLink;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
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
    ISender? sender = null,
    IDateTimeProvider? dateTimeProvider = null)
    : IRequestHandler<RegisterMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        RegisterMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var nowUtc = dateTimeProvider?.UtcNow ?? DateTime.UtcNow;
        var vnToday = dateTimeProvider?.TodayVietnam ?? DateOnly.FromDateTime(nowUtc.AddHours(7));

        var prereqResult = await LoadAndValidatePrerequisitesAsync(command, nowUtc, vnToday, cancellationToken);
        if (!prereqResult.IsSuccess)
            return Result.Failure<MemberPackageDetailDto>(prereqResult.Error);

        var (member, memberDetail, package, trainer, creatorId, salesId) = prereqResult.Value;
        var contractNumber = string.IsNullOrWhiteSpace(command.ContractNumber)
            ? await memberPackageRepository.GenerateNextContractNumberAsync(vnToday, cancellationToken)
            : command.ContractNumber;

        var memberPackage = MemberPackage.Register(
            member.Id, package, trainer, command.TrainerId, command.StartDate, command.Price,
            command.DiscountPercent, command.DiscountAmount,
            command.BonusMonths, command.BonusDays, command.BonusSessions,
            command.ApplyVat, command.VatPercent,
            contractNumber, command.ContractDate ?? vnToday, creatorId, salesId,
            command.CustomerSignedDate, command.RequireElectronicSignature,
            command.CouponCode, command.PromotionName, command.Terms, command.Note);

        if (command.RequireElectronicSignature && sender is not null)
        {
            return await CompleteWithElectronicSignatureAsync(
                member, memberDetail, package, memberPackage, cancellationToken);
        }

        return await CompleteWithDirectPaymentAsync(
            member, memberDetail, package, memberPackage, command.PaymentMethod,
            contractNumber, creatorId, nowUtc, vnToday, cancellationToken);
    }

    private async Task<Result<(Member Member, MemberDetailDto? MemberDetail, Package Package, Trainer? Trainer, Guid? CreatorId, Guid? SalesId)>>
        LoadAndValidatePrerequisitesAsync(
            RegisterMemberPackageCommand command,
            DateTime nowUtc,
            DateOnly vnToday,
            CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        var memberError = member switch
        {
            null or { IsDeleted: true } => MemberErrors.NotFound,
            { MemberStatus: MemberStatus.Inactive } => MemberErrors.AccountLocked,
            { MemberStatus: MemberStatus.Suspended } => MemberErrors.AccountSuspended,
            _ => null
        };
        if (memberError is not null)
            return Result.Failure<(Member, MemberDetailDto?, Package, Trainer?, Guid?, Guid?)>(memberError);

        var package = await packageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (package is null || package.IsDeleted)
            return Result.Failure<(Member, MemberDetailDto?, Package, Trainer?, Guid?, Guid?)>(PackageErrors.NotFound);

        var utcToday = DateOnly.FromDateTime(nowUtc);
        if (command.StartDate < (utcToday < vnToday ? utcToday : vnToday))
            return Result.Failure<(Member, MemberDetailDto?, Package, Trainer?, Guid?, Guid?)>(MemberPackageErrors.InvalidStartDate);

        var trainerResult = await ResolveTrainerAsync(package, command.TrainerId, cancellationToken);
        if (!trainerResult.IsSuccess)
            return Result.Failure<(Member, MemberDetailDto?, Package, Trainer?, Guid?, Guid?)>(trainerResult.Error);

        var staffResult = await ResolveCreatorAndSalesAsync(command.CreatorEmployeeId, command.SalesEmployeeId, cancellationToken);
        if (!staffResult.IsSuccess)
            return Result.Failure<(Member, MemberDetailDto?, Package, Trainer?, Guid?, Guid?)>(staffResult.Error);

        var memberDetail = await memberRepository.GetMemberDetailByIdAsync(member!.Id, cancellationToken);
        return Result.Success((member, memberDetail, package, trainerResult.Value, staffResult.Value.CreatorId, staffResult.Value.SalesId));
    }

    private async Task<Result<Trainer?>> ResolveTrainerAsync(
        Package package,
        Guid? trainerId,
        CancellationToken cancellationToken)
    {
        Trainer? trainer = null;
        if (trainerId.HasValue && trainerRepository is not null)
        {
            trainer = await trainerRepository.GetByIdAsync(trainerId.Value, cancellationToken);
            if (trainer is null)
                return Result.Failure<Trainer?>(TrainerErrors.NotFound);
        }

        return package.TotalSessions is > 0 && trainer is null
            ? Result.Failure<Trainer?>(MemberPackageErrors.TrainerRequired)
            : Result.Success(trainer);
    }

    private async Task<Result<(Guid? CreatorId, Guid? SalesId)>> ResolveCreatorAndSalesAsync(
        Guid? creatorEmployeeId,
        Guid? salesEmployeeId,
        CancellationToken cancellationToken)
    {
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        var creatorResult = await ResolveEmployeeUserIdAsync(creatorEmployeeId, cancellationToken);
        if (!creatorResult.IsSuccess)
            return Result.Failure<(Guid?, Guid?)>(creatorResult.Error);

        var salesResult = await ResolveEmployeeUserIdAsync(salesEmployeeId, cancellationToken);
        if (!salesResult.IsSuccess)
            return Result.Failure<(Guid?, Guid?)>(salesResult.Error);

        var creatorId = creatorResult.Value ?? currentUserId;
        return Result.Success((creatorId, salesResult.Value ?? creatorId));
    }

    private async Task<Result<Guid?>> ResolveEmployeeUserIdAsync(Guid? employeeId, CancellationToken cancellationToken)
    {
        if (!employeeId.HasValue || employeeRepository is null)
            return Result.Success(employeeId);

        var performer = await employeeRepository.ResolvePerformerAsync(employeeId.Value, cancellationToken);
        return performer is null
            ? Result.Failure<Guid?>(EmployeeErrors.PerformerNotFound)
            : Result.Success<Guid?>(performer.Value.UserId);
    }

    private async Task<Result<MemberPackageDetailDto>> CompleteWithElectronicSignatureAsync(
        Member member,
        MemberDetailDto? memberDetail,
        Package package,
        MemberPackage memberPackage,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(memberDetail?.Email))
            return Result.Failure<MemberPackageDetailDto>(ElectronicContractErrors.MemberEmailRequired);

        memberPackage.MarkPendingSignature();
        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await memberPackageRepository.AddAsync(memberPackage, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var contractResult = await sender!.Send(
            new SendSigningLinkCommand(memberPackage.Id, ElectronicContractDocumentType.Registration, null, EnforceCooldown: false),
            cancellationToken);
        if (!contractResult.IsSuccess)
            return Result.Failure<MemberPackageDetailDto>(contractResult.Error);

        await notificationService.NotifyActivityAsync(
            "Khởi tạo hợp đồng chờ ký điện tử",
            $"đã tạo hợp đồng {memberPackage.ContractNumber ?? package.PackageCode} ({NotificationFormatter.PackageLabel(package.Name)}) và gửi Email mời hội viên ký điện tử.",
            NotificationType.Document,
            additionalRecipientUserIds: [member.UserId],
            cancellationToken: cancellationToken);

        var detailDto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        if (detailDto is null)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);

        detailDto.ElectronicContract = contractResult.Value;
        return Result.Success(detailDto);
    }

    private async Task<Result<MemberPackageDetailDto>> CompleteWithDirectPaymentAsync(
        Member member,
        MemberDetailDto? memberDetail,
        Package package,
        MemberPackage memberPackage,
        string? paymentMethod,
        string contractNumber,
        Guid? creatorId,
        DateTime nowUtc,
        DateOnly vnToday,
        CancellationToken cancellationToken)
    {
        var customerName = memberDetail?.FullName ?? member.MemberCode;
        var customerPhone = memberDetail?.PhoneNumber ?? member.EmergencyContactPhone;
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(vnToday, cancellationToken);
        var referenceType = await packageRepository.ResolveInvoiceReferenceTypeAsync(package, cancellationToken);

        var paymentBuildResult = await CreateInvoiceAndPaymentAsync(
            member, memberDetail?.Email, package, memberPackage, paymentMethod,
            contractNumber, invoiceNumber, referenceType, customerName, customerPhone,
            creatorId, nowUtc, cancellationToken);
        if (!paymentBuildResult.IsSuccess)
            return Result.Failure<MemberPackageDetailDto>(paymentBuildResult.Error);

        var (invoice, payment, paymentInfo) = paymentBuildResult.Value;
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

        var detailDto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(memberPackage.Id, cancellationToken);
        if (detailDto is null)
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);

        detailDto.PaymentInfo = paymentInfo;
        return Result.Success(detailDto);
    }

    private async Task<Result<(Invoice Invoice, Payment Payment, PaymentGatewayInfoDto? PaymentInfo)>> CreateInvoiceAndPaymentAsync(
        Member member,
        string? memberEmail,
        Package package,
        MemberPackage memberPackage,
        string? paymentMethod,
        string contractNumber,
        string invoiceNumber,
        string referenceType,
        string customerName,
        string? customerPhone,
        Guid? creatorId,
        DateTime nowUtc,
        CancellationToken cancellationToken)
    {
        var effectivePrice = memberPackage.PriceAtPurchase;
        var finalTotalAmount = memberPackage.FinalTotalAmount;
        var description = $"Đăng ký gói {package.Name} ({contractNumber})";
        if (PaymentMethodType.IsOnlineGateway(paymentMethod))
        {
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(orderCode, finalTotalAmount, $"DK goi {package.PackageCode}", customerName, memberEmail, customerPhone),
                cancellationToken);
            if (!gatewayResult.IsSuccess)
                return Result.Failure<(Invoice, Payment, PaymentGatewayInfoDto?)>(gatewayResult.Error);

            var pendingInvoice = Invoice.Create(
                invoiceNumber, referenceType, memberPackage.Id, effectivePrice, finalTotalAmount,
                member.Id, customerName, customerPhone, creatorId, description: description);
            var pendingPayment = Payment.Create(
                pendingInvoice.Id, PaymentMethodType.VietQr, finalTotalAmount,
                orderCode.ToString(), creatorId, expiresAt: gatewayResult.Value.ExpiresAt);
            var paymentInfo = PaymentGatewayInfoDto.FromGateway(gatewayResult.Value, pendingInvoice, finalTotalAmount);
            return Result.Success<(Invoice, Payment, PaymentGatewayInfoDto?)>((pendingInvoice, pendingPayment, paymentInfo));
        }

        memberPackage.Activate();
        var paidInvoice = Invoice.CreatePaid(
            invoiceNumber, referenceType, memberPackage.Id, effectivePrice, finalTotalAmount,
            nowUtc, member.Id, customerName, customerPhone, creatorId, description: description);
        var cashPayment = Payment.CreateSuccess(
            paidInvoice.Id, PaymentMethodType.Cash, finalTotalAmount, nowUtc, $"PAY-{invoiceNumber}", creatorId);
        return Result.Success<(Invoice, Payment, PaymentGatewayInfoDto?)>((paidInvoice, cashPayment, null));
    }
}
