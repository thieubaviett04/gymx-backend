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
using GymX.Domain.Entities.Packages;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.TransferMemberPackage;

public sealed class TransferMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    ITrainerRepository trainerRepository,
    IInvoiceRepository invoiceRepository,
    IContractTransferRepository transferHistoryRepository,
    IContractTicketLifecycleService lifecycleService,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IEmployeeRepository? employeeRepository = null)
    : IRequestHandler<TransferMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        TransferMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        if (command.SourceMemberId == command.TargetMemberId)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.InvalidTargetMember);
        }

        var sourcePackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.SourceMemberId, cancellationToken);

        if (sourcePackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound(MemberPackageErrors.NotFound.Code, "Không tìm thấy gói tập của hội viên chuyển nhượng."));
        }

        if (sourcePackage.Status != MemberPackageStatus.Active)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict(MemberPackageErrors.NotActive.Code, "Chỉ có thể chuyển nhượng gói tập đang trong trạng thái hiệu lực."));
        }

        var targetMember = await memberRepository.GetByIdAsync(command.TargetMemberId, cancellationToken);
        if (targetMember is null || targetMember.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.TargetNotFound);
        }

        if (targetMember.MemberStatus != MemberStatus.Active)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberErrors.TargetStatusRestricted);
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var transferDate = command.TransferDate ?? vnToday;
        if (transferDate > vnToday)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation(
                    MemberPackageErrors.FutureTransferDateNotAllowed.Code,
                    "Ngày tạo phiếu sang nhượng không được lớn hơn ngày hiện tại. Vui lòng chọn ngày bắt đầu mới nếu muốn hẹn ngày hiệu lực cho bên nhận."));
        }

        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? await transferHistoryRepository.GenerateNextTransferTicketCodeAsync(vnToday, cancellationToken)
            : command.TicketCode;
        var newContractNumber = string.IsNullOrWhiteSpace(command.NewContractNumber)
            ? await memberPackageRepository.GenerateNextContractNumberAsync(vnToday, cancellationToken)
            : command.NewContractNumber;
        var feePayer = string.IsNullOrWhiteSpace(command.FeePayer) ? "RECIPIENT" : command.FeePayer;

        var remainingDays = Math.Max(0, sourcePackage.EndDate.DayNumber - transferDate.DayNumber);

        if (transferDate >= sourcePackage.EndDate || remainingDays <= 0)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation(
                    MemberPackageErrors.NoRemainingDaysToTransfer.Code,
                    $"Ngày tạo phiếu sang nhượng ({transferDate:dd/MM/yyyy}) phải trước hạn kết thúc hợp đồng ({sourcePackage.EndDate:dd/MM/yyyy}) để còn ít nhất 1 ngày hiệu lực."));
        }

        var sourceInvoices = await invoiceRepository.GetByReferenceIdAsync(sourcePackage.Id, cancellationToken);
        var sourcePaid = sourceInvoices
            .Where(i =>
                string.Equals(i.Status, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageFreeze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageTransfer, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageCancellation, StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);
        var transferredDebt = Math.Max(0m, sourcePackage.PriceAtPurchase + sourcePackage.VatAmount - sourcePaid);
        var usedValue = sourcePackage.CalculateUsedValue(transferDate);
        var remainingValue = Math.Max(0m, sourcePackage.PriceAtPurchase - usedValue);

        var package = await packageRepository.GetByIdAsync(sourcePackage.PackageId, cancellationToken);
        var packageDetail = await packageRepository.GetPackageDetailByIdAsync(sourcePackage.PackageId, cancellationToken);
        var isPtPackage = sourcePackage.TotalSessions is > 0
            || sourcePackage.TrainerId.HasValue
            || packageDetail?.TotalSessions is > 0
            || Package.IsPtCategory(packageDetail?.CategoryCode, packageDetail?.CategoryName);

        Guid? targetTrainerId = sourcePackage.TrainerId;
        var targetTrainerPricePerSession = 0m;
        if (isPtPackage && command.TrainerId.HasValue)
        {
            if (command.TrainerId.Value == Guid.Empty)
            {
                targetTrainerId = null;
            }
            else
            {
                var trainer = await trainerRepository.GetByIdAsync(command.TrainerId.Value, cancellationToken);
                if (trainer is null)
                {
                    return Result.Failure<MemberPackageDetailDto>(TrainerErrors.NotFound);
                }
                targetTrainerId = trainer.Id;
                targetTrainerPricePerSession = trainer.PricePerSession;
            }
        }
        else if (isPtPackage && targetTrainerId.HasValue)
        {
            var existingTargetTrainer = await trainerRepository.GetByIdAsync(targetTrainerId.Value, cancellationToken);
            targetTrainerPricePerSession = existingTargetTrainer?.PricePerSession ?? 0m;
        }

        var sourceTrainerPricePerSession = 0m;
        if (isPtPackage && sourcePackage.TrainerId.HasValue)
        {
            var sourceTrainer = sourcePackage.TrainerId == targetTrainerId && targetTrainerPricePerSession > 0
                ? null
                : await trainerRepository.GetByIdAsync(sourcePackage.TrainerId.Value, cancellationToken);
            sourceTrainerPricePerSession = sourcePackage.TrainerId == targetTrainerId
                ? targetTrainerPricePerSession
                : (sourceTrainer?.PricePerSession ?? 0m);
        }

        var (_, _, trainerUpgradeFee) = sourcePackage.CalculateTrainerUpgradeFee(
            isPtPackage,
            sourceTrainerPricePerSession,
            targetTrainerId,
            targetTrainerPricePerSession);

        var newStartDate = transferDate;
        var activateImmediately = command.ActivateImmediately;
        if (command.SequentialPackageId.HasValue)
        {
            var seqPkg = await memberPackageRepository.GetByIdAndMemberIdAsync(command.SequentialPackageId.Value, command.TargetMemberId, cancellationToken);
            if (seqPkg is null ||
                seqPkg.PackageId != sourcePackage.PackageId ||
                (seqPkg.Status != MemberPackageStatus.Active &&
                 seqPkg.Status != MemberPackageStatus.Suspended &&
                 seqPkg.Status != MemberPackageStatus.Pending))
            {
                return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.InvalidSequentialPackage);
            }

            var sameTrainer = !isPtPackage
                || (!targetTrainerId.HasValue && !seqPkg.TrainerId.HasValue)
                || (targetTrainerId.HasValue && seqPkg.TrainerId.HasValue && targetTrainerId.Value == seqPkg.TrainerId.Value);
            if (!sameTrainer)
            {
                return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.TrainerMismatchForSequential);
            }

            newStartDate = seqPkg.EndDate.AddDays(1);
            activateImmediately = false;
        }
        else
        {
            if (!command.ActivateImmediately && command.NewStartDate.HasValue && command.NewStartDate.Value > transferDate)
            {
                newStartDate = command.NewStartDate.Value;
            }

            var overlappingTarget = await memberPackageRepository.FindOverlappingTargetPackageAsync(
                command.TargetMemberId,
                sourcePackage.PackageId,
                newStartDate,
                targetTrainerId,
                isPtPackage,
                cancellationToken);
            if (overlappingTarget is not null)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Conflict(
                        MemberPackageErrors.DuplicateTargetPackage.Code,
                        isPtPackage
                            ? $"Hội viên nhận đang có hợp đồng cùng gói PT với cùng HLV còn hiệu lực đến {overlappingTarget.EndDate:dd/MM/yyyy}. Vui lòng chọn nối tiếp hợp đồng hoặc đổi HLV phụ trách."
                            : $"Hội viên nhận đang có hợp đồng cùng gói còn hiệu lực đến {overlappingTarget.EndDate:dd/MM/yyyy}. Vui lòng chọn nối tiếp hợp đồng."));
            }

            if (newStartDate > vnToday)
            {
                activateImmediately = false;
            }
        }

        var newEndDate = newStartDate.AddDays(remainingDays);
        var transferFeeAmount = Math.Max(0m, command.TransferFee ?? 0m);
        var feeBase = transferFeeAmount + trainerUpgradeFee;
        var vatPricing = VatPricing.Calculate(feeBase, command.ApplyVat, command.VatPercent, command.PriceIncludesVat);
        var (vatAmount, totalAmount) = (vatPricing.VatAmount, vatPricing.TotalWithVat);

        var invoiceDescription = trainerUpgradeFee > 0 && transferFeeAmount > 0
            ? $"Phí sang nhượng & chênh lệch nâng PT - Phiếu {ticketCode}"
            : (trainerUpgradeFee > 0
                ? $"Phụ thu chênh lệch nâng PT - Phiếu {ticketCode}"
                : $"Phí sang nhượng hợp đồng - Phiếu {ticketCode}");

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
            const string referenceType = InvoiceReferenceType.PackageTransfer;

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

                invoice = Invoice.Create(invoiceNumber, referenceType, sourcePackage.Id, vatPricing.PreVatAmount, totalAmount, payerMemberId, customerName, customerPhone, effectiveSalesUserId, description: invoiceDescription);
                payment = Payment.Create(invoice.Id, PaymentMethodType.VietQr, totalAmount, orderCode.ToString(), effectiveSalesUserId, null, gatewayResult.Value.ExpiresAt);
                paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, totalAmount);
            }
            else
            {
                invoice = Invoice.CreatePaid(invoiceNumber, referenceType, sourcePackage.Id, vatPricing.PreVatAmount, totalAmount, nowUtc, payerMemberId, customerName, customerPhone, effectiveSalesUserId, description: invoiceDescription);
                payment = Payment.CreateSuccess(invoice.Id, PaymentMethodType.Cash, totalAmount, nowUtc, $"PAY-{invoiceNumber}", effectiveSalesUserId);
            }
        }

        var transferHistory = MemberPackageTransferHistory.Create(
            ticketCode,
            sourcePackage.Id,
            null,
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
            feeBase - trainerUpgradeFee,
            feePayer,
            command.ApplyVat,
            command.VatPercent,
            vatAmount,
            command.PriceIncludesVat,
            totalAmount,
            isOnlineGateway ? 0m : (command.PaidAmount ?? totalAmount),
            command.PaymentMethod ?? PaymentMethodType.Cash,
            invoice?.Id,
            effectiveSalesUserId,
            activateImmediately,
            null,
            null,
            isOnlineGateway ? TransferTicketStatus.PendingPayment : TransferTicketStatus.AutoApproved,
            createdByName,
            targetTrainerId,
            trainerUpgradeFee);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (invoice is not null) await invoiceRepository.AddAsync(invoice, cancellationToken);
            if (payment is not null) await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            if (!isOnlineGateway)
            {
                await lifecycleService.MaterializeOrActivateTransferTicketAsync(
                    transferHistory,
                    sourcePackage,
                    command.PaidAmount ?? totalAmount,
                    effectiveSalesUserId,
                    createdByName ?? "System",
                    cancellationToken);
            }
            await transferHistoryRepository.AddAsync(transferHistory, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var packageDisplay = string.IsNullOrWhiteSpace(package?.Name) ? string.Empty : $" - {NotificationFormatter.PackageLabel(package.Name)}";
        await notificationService.NotifyActivityAsync(
            "Chuyển nhượng hợp đồng",
            $"đã lập phiếu chuyển nhượng {ticketCode} cho hợp đồng {newContractNumber}{packageDisplay} (Phí: {NotificationFormatter.Currency(totalAmount)}).",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        var resultPackageId = transferHistory.TargetMemberPackageId ?? sourcePackage.Id;
        var dto = await memberPackageRepository.GetMemberPackageDetailDtoAsync(resultPackageId, cancellationToken);
        if (dto is null)
        {
            return Result.Failure<MemberPackageDetailDto>(MemberPackageErrors.NotFound);
        }

        if (isOnlineGateway)
        {
            dto.Status = MemberPackageStatus.PendingPayment;
        }
        dto.TransferFee = totalAmount;
        dto.FeePayer = feePayer;
        dto.TicketId = transferHistory.Id;
        dto.LastTicketCode = ticketCode;
        dto.PaymentInfo = paymentInfo;
        return Result.Success(dto);
    }
}
