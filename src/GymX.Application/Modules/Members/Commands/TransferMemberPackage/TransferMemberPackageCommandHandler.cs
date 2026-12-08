using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.Commands.ContractTickets;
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
    ITrainerRepository trainerRepository,
    IInvoiceRepository invoiceRepository,
    IGenericRepository<Invoice> invoiceGenericRepository,
    IGenericRepository<MemberPackageTransferHistory> transferHistoryRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeHistoryRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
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
        if (transferDate > vnToday)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation(
                    "MemberPackage.FutureTransferDateNotAllowed",
                    "Ngày tạo phiếu sang nhượng không được lớn hơn ngày hiện tại. Vui lòng chọn ngày bắt đầu mới nếu muốn hẹn ngày hiệu lực cho bên nhận."));
        }
        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? VatPricingHelper.GenerateTicketCode("CN")
            : command.TicketCode;
        var newContractNumber = string.IsNullOrWhiteSpace(command.NewContractNumber)
            ? VatPricingHelper.GenerateTicketCode("HD")
            : command.NewContractNumber;
        var feePayer = string.IsNullOrWhiteSpace(command.FeePayer) ? "RECIPIENT" : command.FeePayer;

        var totalDays = Math.Max(1, sourcePackage.EndDate.DayNumber - sourcePackage.StartDate.DayNumber);
        var remainingDays = Math.Max(0, sourcePackage.EndDate.DayNumber - transferDate.DayNumber);

        if (transferDate >= sourcePackage.EndDate || remainingDays <= 0)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Validation(
                    "MemberPackage.NoRemainingDaysToTransfer",
                    $"Ngày tạo phiếu sang nhượng ({transferDate:dd/MM/yyyy}) phải trước hạn kết thúc hợp đồng ({sourcePackage.EndDate:dd/MM/yyyy}) để còn ít nhất 1 ngày hiệu lực."));
        }

        var sourceInvoices = (await invoiceGenericRepository.GetAllAsync(cancellationToken)).Where(i => i.ReferenceId == sourcePackage.Id).ToList();
        var sourcePaid = sourceInvoices
            .Where(i =>
                string.Equals(i.Status, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageFreeze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageTransfer, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageCancellation, StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);
        var transferredDebt = Math.Max(0m, sourcePackage.PriceAtPurchase + sourcePackage.VatAmount - sourcePaid);
        var usedValue = sourcePackage.TotalSessions.HasValue && sourcePackage.TotalSessions.Value > 0
            ? Math.Round(sourcePackage.PriceAtPurchase * (sourcePackage.UsedSessions ?? 0) / sourcePackage.TotalSessions.Value, 0, MidpointRounding.AwayFromZero)
            : Math.Round(sourcePackage.PriceAtPurchase * Math.Clamp(totalDays - remainingDays, 0, totalDays) / totalDays, 0, MidpointRounding.AwayFromZero);
        var remainingValue = Math.Max(0m, sourcePackage.PriceAtPurchase - usedValue);

        var package = await packageRepository.GetByIdAsync(sourcePackage.PackageId, cancellationToken);
        var packageDetail = await packageRepository.GetPackageDetailByIdAsync(sourcePackage.PackageId, cancellationToken);
        var isPtPackage = sourcePackage.TotalSessions is > 0
            || sourcePackage.TrainerId.HasValue
            || packageDetail?.TotalSessions is > 0
            || Domain.Entities.Packages.Package.IsPtCategory(packageDetail?.CategoryCode, packageDetail?.CategoryName);

        Guid? targetTrainerId = sourcePackage.TrainerId;
        decimal targetTrainerPricePerSession = 0m;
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
                    return Result.Failure<MemberPackageDetailDto>(
                        Error.NotFound("Trainer.NotFound", "Không tìm thấy thông tin huấn luyện viên được chọn."));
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

        decimal sourceTrainerPricePerSession = 0m;
        if (isPtPackage && sourcePackage.TrainerId.HasValue)
        {
            var sourceTrainer = sourcePackage.TrainerId == targetTrainerId && targetTrainerPricePerSession > 0
                ? null
                : await trainerRepository.GetByIdAsync(sourcePackage.TrainerId.Value, cancellationToken);
            sourceTrainerPricePerSession = sourcePackage.TrainerId == targetTrainerId
                ? targetTrainerPricePerSession
                : (sourceTrainer?.PricePerSession ?? 0m);
        }

        var (_, _, trainerUpgradeFee) = ContractTicketActivationHelper.CalculateTrainerUpgradeFee(
            isPtPackage,
            sourcePackage.TrainerId,
            sourceTrainerPricePerSession,
            targetTrainerId,
            targetTrainerPricePerSession,
            sourcePackage.PriceAtPurchase,
            sourcePackage.TotalSessions,
            sourcePackage.RemainingCheckins);

        var newStartDate = transferDate;
        var activateImmediately = command.ActivateImmediately;
        if (command.SequentialPackageId.HasValue)
        {
            var seqPkg = await memberPackageRepository.GetByIdAndMemberIdAsync(command.SequentialPackageId.Value, command.TargetMemberId, cancellationToken);
            if (seqPkg is null ||
                seqPkg.PackageId != sourcePackage.PackageId ||
                (seqPkg.Status != MemberPackageStatus.Active &&
                 seqPkg.Status != MemberPackageStatus.Suspended &&
                 seqPkg.Status != "PENDING"))
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Validation("MemberPackage.InvalidSequentialPackage", "Hợp đồng nối tiếp phải thuộc hội viên nhận, cùng gói tập và đang còn hiệu lực hoặc đang bảo lưu."));
            }
            var sameTrainer = !isPtPackage
                || (!targetTrainerId.HasValue && !seqPkg.TrainerId.HasValue)
                || (targetTrainerId.HasValue && seqPkg.TrainerId.HasValue && targetTrainerId.Value == seqPkg.TrainerId.Value);
            if (!sameTrainer)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Validation("MemberPackage.TrainerMismatchForSequential", "Hợp đồng nối tiếp gói PT phải cùng huấn luyện viên phụ trách."));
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

            var overlappingTarget = (await memberPackageRepository.GetAllAsync(cancellationToken))
                .Where(x => x.MemberId == command.TargetMemberId &&
                            x.PackageId == sourcePackage.PackageId &&
                            x.EndDate >= newStartDate &&
                            (x.Status == MemberPackageStatus.Active ||
                             x.Status == MemberPackageStatus.Suspended ||
                             x.Status == "PENDING") &&
                            (!isPtPackage ||
                             (!targetTrainerId.HasValue && !x.TrainerId.HasValue) ||
                             (targetTrainerId.HasValue && x.TrainerId.HasValue && targetTrainerId.Value == x.TrainerId.Value)))
                .OrderByDescending(x => x.EndDate)
                .FirstOrDefault();
            if (overlappingTarget is not null)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.Conflict(
                        "MemberPackage.DuplicateTargetPackage",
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
        var (_, vatAmount, totalAmount) = VatPricingHelper.Calculate(feeBase, command.ApplyVat, command.VatPercent, command.PriceIncludesVat);
        var invoiceDescription = trainerUpgradeFee > 0 && transferFeeAmount > 0
            ? $"Phí sang nhượng & chênh lệch nâng PT - Phiếu {ticketCode}"
            : (trainerUpgradeFee > 0
                ? $"Phụ thu chênh lệch nâng PT - Phiếu {ticketCode}"
                : $"Phí sang nhượng hợp đồng - Phiếu {ticketCode}");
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

                invoice = Invoice.Create(invoiceNumber, referenceType, sourcePackage.Id, totalAmount, totalAmount, payerMemberId, customerName, customerPhone, command.SalesEmployeeId ?? currentUserId, description: invoiceDescription);
                payment = Payment.Create(invoice.Id, PaymentMethodType.VietQr, totalAmount, orderCode.ToString(), currentUserId, null, gatewayResult.Value.ExpiresAt);
                paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, totalAmount);
            }
            else
            {
                invoice = Invoice.CreatePaid(invoiceNumber, referenceType, sourcePackage.Id, totalAmount, totalAmount, nowUtc, payerMemberId, customerName, customerPhone, command.SalesEmployeeId ?? currentUserId, description: invoiceDescription);
                payment = Payment.CreateSuccess(invoice.Id, PaymentMethodType.Cash, totalAmount, nowUtc, $"PAY-{invoiceNumber}", currentUserId);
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
            command.SalesEmployeeId ?? currentUserId,
            activateImmediately,
            null,
            null,
            isOnlineGateway ? TransferTicketStatus.PendingPayment : TransferTicketStatus.AutoApproved,
            currentUserService.Email,
            targetTrainerId,
            trainerUpgradeFee);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (invoice is not null) await invoiceRepository.AddAsync(invoice, cancellationToken);
            if (payment is not null) await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            if (!isOnlineGateway)
            {
                await ContractTicketActivationHelper.MaterializeOrActivateTransferTicketAsync(
                    transferHistory,
                    sourcePackage,
                    command.PaidAmount ?? totalAmount,
                    freezeHistoryRepository,
                    memberPackageRepository,
                    currentUserId,
                    currentUserService.Email ?? "System",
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

        return Result.Success(new MemberPackageDetailDto
        {
            Id = transferHistory.TargetMemberPackageId ?? sourcePackage.Id,
            PackageId = sourcePackage.PackageId,
            PackageName = package?.Name ?? string.Empty,
            PackageCode = package?.PackageCode ?? string.Empty,
            Status = isOnlineGateway
                ? MemberPackageStatus.PendingPayment
                : MemberPackageStatus.Active,
            StartDate = newStartDate.ToString("yyyy-MM-dd"),
            EndDate = newEndDate.ToString("yyyy-MM-dd"),
            TotalSessions = sourcePackage.TotalSessions,
            UsedSessions = 0,
            RemainingSessions = sourcePackage.RemainingCheckins,
            Price = transferredDebt,
            TrainerId = targetTrainerId,
            ContractNumber = newContractNumber,
            TransferFee = totalAmount,
            FeePayer = feePayer,
            TicketId = transferHistory.Id,
            LastTicketCode = ticketCode,
            CreatedDate = transferHistory.CreatedDate,
            PaymentInfo = paymentInfo
        });
    }
}
