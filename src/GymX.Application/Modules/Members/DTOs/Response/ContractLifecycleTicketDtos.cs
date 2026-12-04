namespace GymX.Application.Modules.Members.DTOs.Response;

public class TicketContractImpactDto
{
    public string? PackageName { get; set; }
    public string? ContractNumber { get; set; }
    public string? PreviousStartDate { get; set; }
    public string? NewStartDate { get; set; }
    public string? PreviousEndDate { get; set; }
    public string? NewEndDate { get; set; }
    public int? PreviousTotalSessions { get; set; }
    public int? NewTotalSessions { get; set; }
    public decimal? PreviousTotalAmount { get; set; }
    public decimal? NewTotalAmount { get; set; }
    public decimal? PreviousRemainingDebt { get; set; }
    public decimal? NewRemainingDebt { get; set; }
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
}

public class TicketInvoiceItemDto
{
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? PaymentMethod { get; set; }
    public DateTime IssuedAt { get; set; }
}

public class RenewalTicketSummaryDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid MemberPackageId { get; set; }
    public string? ContractNumber { get; set; }
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string? MemberPhone { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public int RenewalNumber { get; set; }
    public string RenewalType { get; set; } = string.Empty;
    public string ExtensionDate { get; set; } = string.Empty;
    public int AddedMonths { get; set; }
    public int AddedDays { get; set; }
    public int AddedSessions { get; set; }
    public string PreviousEndDate { get; set; } = string.Empty;
    public string NewEndDate { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingDebt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? CreatedByName { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class RenewalTicketDetailDto : RenewalTicketSummaryDto
{
    public string PreviousStartDate { get; set; } = string.Empty;
    public string NewStartDate { get; set; } = string.Empty;
    public decimal BasePrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public bool PriceIncludesVat { get; set; }
    public string? PaymentMethod { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public string? SalesEmployeeName { get; set; }
    public string? Note { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CancelledByName { get; set; }
    public TicketContractImpactDto ContractImpact { get; set; } = new();
    public List<TicketInvoiceItemDto> Invoices { get; set; } = [];
}

public class FreezeTicketSummaryDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid MemberPackageId { get; set; }
    public string? ContractNumber { get; set; }
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string? MemberPhone { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public int FreezeNumber { get; set; }
    public string FreezeStartDate { get; set; } = string.Empty;
    public string ResumeDate { get; set; } = string.Empty;
    public string? ActualResumeDate { get; set; }
    public int FreezeMonths { get; set; }
    public int FreezeDays { get; set; }
    public int AddedExtensionDays { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingDebt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class FreezeTicketDetailDto : FreezeTicketSummaryDto
{
    public decimal FreezeFee { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public bool PriceIncludesVat { get; set; }
    public string? PaymentMethod { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public string? SalesEmployeeName { get; set; }
    public string? Note { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CancelledByName { get; set; }
    public TicketContractImpactDto ContractImpact { get; set; } = new();
    public List<TicketInvoiceItemDto> Invoices { get; set; } = [];
}

public class TransferTicketSummaryDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid SourceMemberPackageId { get; set; }
    public Guid? TargetMemberPackageId { get; set; }
    public string? SourceContractNumber { get; set; }
    public string? NewContractNumber { get; set; }
    public Guid SourceMemberId { get; set; }
    public string SourceMemberCode { get; set; } = string.Empty;
    public string SourceMemberName { get; set; } = string.Empty;
    public string? SourceMemberPhone { get; set; }
    public Guid TargetMemberId { get; set; }
    public string TargetMemberCode { get; set; } = string.Empty;
    public string TargetMemberName { get; set; } = string.Empty;
    public string? TargetMemberPhone { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string TransferDate { get; set; } = string.Empty;
    public int RemainingDays { get; set; }
    public int? RemainingSessions { get; set; }
    public decimal TransferredDebtAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingDebt { get; set; }
    public string FeePayer { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? CreatedByName { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class TransferTicketDetailDto : TransferTicketSummaryDto
{
    public Guid? SequentialPackageId { get; set; }
    public decimal SourcePaidSnapshot { get; set; }
    public decimal UsedValueSnapshot { get; set; }
    public decimal RemainingValueSnapshot { get; set; }
    public string NewStartDate { get; set; } = string.Empty;
    public string NewEndDate { get; set; } = string.Empty;
    public decimal TransferFee { get; set; }
    public decimal TrainerUpgradeFee { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public bool PriceIncludesVat { get; set; }
    public string? PaymentMethod { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public string? SalesEmployeeName { get; set; }
    public bool ActivateImmediately { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CancelledByName { get; set; }
    public TicketContractImpactDto ContractImpact { get; set; } = new();
    public List<TicketInvoiceItemDto> Invoices { get; set; } = [];
}

public class CancellationTicketSummaryDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid MemberPackageId { get; set; }
    public string? ContractNumber { get; set; }
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string? MemberPhone { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string CancelDate { get; set; } = string.Empty;
    public decimal TotalPaidSnapshot { get; set; }
    public decimal UsedValueSnapshot { get; set; }
    public decimal CancelFee { get; set; }
    public decimal RefundAmount { get; set; }
    public string? RefundDate { get; set; }
    public string? Reason { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? CreatedByName { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class CancellationTicketDetailDto : CancellationTicketSummaryDto
{
    public string? RefundPaymentMethod { get; set; }
    public Guid? ExpenseId { get; set; }
    public string? Note { get; set; }
    public string PreviousPackageStatus { get; set; } = string.Empty;
    public DateTime? RevokedAt { get; set; }
    public string? RevokedByName { get; set; }
    public string? RevokeReason { get; set; }
    public TicketContractImpactDto ContractImpact { get; set; } = new();
    public List<TicketInvoiceItemDto> Invoices { get; set; } = [];
}

public class SequentialPackageOptionDto
{
    public Guid MemberPackageId { get; set; }
    public string? ContractNumber { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string EndDate { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid? TrainerId { get; set; }
    public string? TrainerName { get; set; }
    public bool MatchesTrainer { get; set; }
}

public class TransferPreviewDto
{
    public Guid MemberPackageId { get; set; }
    public decimal SourcePaidAmount { get; set; }
    public decimal UsedValue { get; set; }
    public decimal RemainingValue { get; set; }
    public int RemainingDays { get; set; }
    public int? RemainingSessions { get; set; }
    public decimal RemainingDebt { get; set; }
    public bool IsPtPackage { get; set; }
    public Guid? SourceTrainerId { get; set; }
    public string? SourceTrainerName { get; set; }
    public decimal SourceTrainerPricePerSession { get; set; }
    public decimal TargetTrainerPricePerSession { get; set; }
    public decimal TrainerUpgradeFee { get; set; }
    public bool RequireSequential { get; set; }
    public List<SequentialPackageOptionDto> SequentialPackages { get; set; } = [];
}

public class CancelPreviewDto
{
    public Guid MemberPackageId { get; set; }
    public decimal PackagePrice { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal UsedValue { get; set; }
    public decimal RemainingDebt { get; set; }
    public string CurrentStatus { get; set; } = string.Empty;
}
