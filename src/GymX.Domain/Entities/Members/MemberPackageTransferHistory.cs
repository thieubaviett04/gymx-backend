using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;

namespace GymX.Domain.Entities.Members;

public class MemberPackageTransferHistory : EntityAuditBase
{
    public string TicketCode { get; private set; } = string.Empty;
    public Guid SourceMemberPackageId { get; private set; }
    public Guid? TargetMemberPackageId { get; private set; }
    public Guid? SequentialPackageId { get; private set; }
    public Guid? TargetTrainerId { get; private set; }
    public Guid SourceMemberId { get; private set; }
    public Guid TargetMemberId { get; private set; }
    public DateOnly TransferDate { get; private set; }
    public string? NewContractNumber { get; private set; }
    public int RemainingDays { get; private set; }
    public int? RemainingSessions { get; private set; }
    public decimal SourcePaidSnapshot { get; private set; }
    public decimal UsedValueSnapshot { get; private set; }
    public decimal RemainingValueSnapshot { get; private set; }
    public decimal TransferredDebtAmount { get; private set; }
    public DateOnly NewStartDate { get; private set; }
    public DateOnly NewEndDate { get; private set; }
    public decimal TransferFee { get; private set; }
    public decimal TrainerUpgradeFee { get; private set; }
    public string FeePayer { get; private set; } = TransferFeePayer.Recipient;
    public bool ApplyVat { get; private set; }
    public decimal VatPercent { get; private set; }
    public decimal VatAmount { get; private set; }
    public bool PriceIncludesVat { get; private set; }
    public decimal TotalAmount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public string? PaymentMethod { get; private set; }
    public Guid? InvoiceId { get; private set; }
    public Guid? SalesEmployeeId { get; private set; }
    public bool ActivateImmediately { get; private set; }
    public string? Reason { get; private set; }
    public string? Note { get; private set; }
    public string Status { get; private set; } = TransferTicketStatus.AutoApproved;
    public string? CreatedByName { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }
    public string? CancelledByName { get; private set; }

    protected MemberPackageTransferHistory() { }

    public static MemberPackageTransferHistory Create(
        string ticketCode,
        Guid sourceMemberPackageId,
        Guid? targetMemberPackageId,
        Guid? sequentialPackageId,
        Guid sourceMemberId,
        Guid targetMemberId,
        DateOnly transferDate,
        string? newContractNumber,
        int remainingDays,
        int? remainingSessions,
        decimal sourcePaidSnapshot,
        decimal usedValueSnapshot,
        decimal remainingValueSnapshot,
        decimal transferredDebtAmount,
        DateOnly newStartDate,
        DateOnly newEndDate,
        decimal transferFee,
        string feePayer,
        bool applyVat,
        decimal vatPercent,
        decimal vatAmount,
        bool priceIncludesVat,
        decimal totalAmount,
        decimal paidAmount,
        string? paymentMethod,
        Guid? invoiceId,
        Guid? salesEmployeeId,
        bool activateImmediately,
        string? reason,
        string? note,
        string status,
        string? createdByName = null,
        Guid? targetTrainerId = null,
        decimal trainerUpgradeFee = 0m)
    {
        return new MemberPackageTransferHistory
        {
            TicketCode = ticketCode,
            SourceMemberPackageId = sourceMemberPackageId,
            TargetMemberPackageId = targetMemberPackageId,
            SequentialPackageId = sequentialPackageId,
            TargetTrainerId = targetTrainerId,
            SourceMemberId = sourceMemberId,
            TargetMemberId = targetMemberId,
            TransferDate = transferDate,
            NewContractNumber = newContractNumber,
            RemainingDays = remainingDays,
            RemainingSessions = remainingSessions,
            SourcePaidSnapshot = sourcePaidSnapshot,
            UsedValueSnapshot = usedValueSnapshot,
            RemainingValueSnapshot = remainingValueSnapshot,
            TransferredDebtAmount = transferredDebtAmount,
            NewStartDate = newStartDate,
            NewEndDate = newEndDate,
            TransferFee = transferFee,
            TrainerUpgradeFee = trainerUpgradeFee,
            FeePayer = string.IsNullOrWhiteSpace(feePayer) ? TransferFeePayer.Recipient : feePayer,
            ApplyVat = applyVat,
            VatPercent = vatPercent,
            VatAmount = vatAmount,
            PriceIncludesVat = priceIncludesVat,
            TotalAmount = totalAmount,
            PaidAmount = paidAmount,
            PaymentMethod = paymentMethod,
            InvoiceId = invoiceId,
            SalesEmployeeId = salesEmployeeId,
            ActivateImmediately = activateImmediately,
            Reason = reason,
            Note = note,
            Status = status,
            CreatedByName = createdByName
        };
    }

    public static MemberPackageTransferHistory CreateForSignature(
        string ticketCode,
        MemberPackage sourcePackage,
        Guid? sequentialPackageId,
        Guid targetMemberId,
        DateOnly transferDate,
        string newContractNumber,
        decimal sourcePaid,
        DateOnly newStartDate,
        decimal? requestedTransferFee,
        decimal trainerUpgradeFee,
        string? requestedFeePayer,
        bool applyVat,
        decimal vatPercent,
        bool priceIncludesVat,
        string? paymentMethod,
        Guid? salesEmployeeId,
        bool activateImmediately,
        string? createdByName,
        Guid? targetTrainerId)
    {
        var remainingDays = sourcePackage.GetRemainingDays(transferDate);
        var transferredDebt = Math.Max(0m, sourcePackage.PriceAtPurchase + sourcePackage.VatAmount - sourcePaid);
        var usedValue = sourcePackage.CalculateUsedValue(transferDate);
        var remainingValue = Math.Max(0m, sourcePackage.PriceAtPurchase - usedValue);
        var transferFeeAmount = Math.Max(0m, requestedTransferFee ?? 0m);
        var vatPricing = VatPricing.Calculate(transferFeeAmount + trainerUpgradeFee, applyVat, vatPercent, priceIncludesVat);
        var feePayer = string.IsNullOrWhiteSpace(requestedFeePayer) ? TransferFeePayer.Recipient : requestedFeePayer;

        return Create(
            ticketCode, sourcePackage.Id, null, sequentialPackageId, sourcePackage.MemberId, targetMemberId,
            transferDate, newContractNumber, remainingDays, sourcePackage.RemainingCheckins,
            sourcePaid, usedValue, remainingValue, transferredDebt,
            newStartDate, newStartDate.AddDays(remainingDays),
            transferFeeAmount, feePayer, applyVat, vatPercent, vatPricing.VatAmount,
            priceIncludesVat, vatPricing.TotalWithVat, 0m, paymentMethod ?? PaymentMethodType.Cash,
            null, salesEmployeeId, activateImmediately, null, null,
            TransferTicketStatus.PendingSignature, createdByName, targetTrainerId, trainerUpgradeFee);
    }

    public decimal GetPreVatAmount() => Math.Max(0m, TotalAmount - VatAmount);

    public Guid ResolvePayerMemberId() =>
        string.Equals(FeePayer, TransferFeePayer.Sender, StringComparison.OrdinalIgnoreCase)
            ? SourceMemberId
            : TargetMemberId;

    public string BuildInvoiceDescription() =>
        TrainerUpgradeFee > 0m && TransferFee > 0m
            ? $"Phí sang nhượng & chênh lệch nâng PT - Phiếu {TicketCode}"
            : TrainerUpgradeFee > 0m
                ? $"Phụ thu chênh lệch nâng PT - Phiếu {TicketCode}"
                : $"Phí sang nhượng hợp đồng - Phiếu {TicketCode}";

    public void AttachTargetPackage(Guid targetMemberPackageId)
    {
        TargetMemberPackageId = targetMemberPackageId;
    }

    public void AttachInvoice(Guid invoiceId)
    {
        InvoiceId = invoiceId;
    }

    public void MarkSignedAwaitingPayment()
    {
        if (Status == TransferTicketStatus.PendingSignature)
        {
            Status = TransferTicketStatus.PendingPayment;
        }
    }

    public void MarkApproved(decimal paidAmount, bool autoApproved = true)
    {
        PaidAmount = paidAmount;
        Status = autoApproved ? TransferTicketStatus.AutoApproved : TransferTicketStatus.Approved;
    }

    public void UpdateDetails(string? reason, string? note, string? feePayer)
    {
        Reason = reason;
        Note = note;
        if (!string.IsNullOrWhiteSpace(feePayer)) FeePayer = feePayer;
    }

    public void Cancel(string? reason = null, string? cancelledByName = null)
    {
        Status = TransferTicketStatus.Cancelled;
        CancelledAt ??= DateTime.UtcNow;
        if (!string.IsNullOrWhiteSpace(reason)) CancelReason = reason;
        if (!string.IsNullOrWhiteSpace(cancelledByName)) CancelledByName = cancelledByName;
    }
}
