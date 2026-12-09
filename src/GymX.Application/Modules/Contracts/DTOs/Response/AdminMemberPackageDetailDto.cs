namespace GymX.Application.Modules.Contracts.DTOs.Response;

public sealed record MemberPackageInvoiceItemDto(
    Guid InvoiceId,
    string InvoiceNumber,
    string ReferenceType,
    decimal Amount,
    string Status,
    string? PaymentMethod,
    DateTime IssuedAt,
    DateTime? PaidAt,
    int PaymentNumber = 1,
    string PaymentType = "Thanh toán đủ",
    string? BranchName = null,
    string? SalesEmployeeName = null,
    string? Note = null);

public sealed record MemberPackageTrainerItemDto(
    Guid TrainerId,
    string TrainerName,
    bool IsPrimary);

public sealed record MemberPackageCompanyInvoiceDto(
    string? TaxCode,
    string? CompanyName,
    string? Address,
    string? Email);

public sealed record MemberPackageFreezeLifecycleDto(
    DateTime? ActivatedAt,
    DateTime? ExpiredAt,
    DateTime? CancelledAt,
    string? CancelReason,
    string? CancelledByName,
    int FreezeCount,
    int TotalFreezeDays,
    DateTime? UpdatedAt);

public sealed record MemberPackageFreezeHistoryItemDto(
    Guid Id,
    string TicketCode,
    int FreezeNumber,
    string FreezeStartDate,
    string ResumeDate,
    string? ActualResumeDate,
    int FreezeDays,
    decimal FreezeFee,
    string? ReceiptCode,
    string? Reason,
    string? Note,
    string Status,
    DateTime CreatedAt);

public sealed record MemberPackageRenewalHistoryItemDto(
    Guid Id,
    string TicketCode,
    int RenewalNumber,
    string PreviousEndDate,
    string NewEndDate,
    int AddedMonths,
    int AddedDays,
    int AddedSessions,
    decimal RenewalFee,
    string? ReceiptCode,
    string? Note,
    string? CreatedByName,
    DateTime CreatedAt);

public sealed record MemberPackagePaymentSummaryDto(
    decimal TotalPaid,
    decimal RemainingDebt,
    string PaymentStatus,
    decimal PackagePrice,
    decimal? UnitPricePerSession,
    decimal VatAmount,
    DateTime? LastPaymentDate);

public sealed record MemberPackageUsageBenefitsDto(
    string PackageMode,
    string PackageUnit,
    int ContractMonths,
    int? ContractSessions,
    int ContractDays,
    string ApplicableDays,
    string ApplicableAreas,
    string ApplicableTimeSlots,
    string ApplicableBranches,
    IReadOnlyList<string> Services,
    IReadOnlyList<string> Benefits);

public sealed record MemberPackageContractHistorySummaryDto(
    string? ContractDate,
    string? CustomerSignedDate,
    DateTime RegisteredAt,
    string? ExpectedStartDate,
    string SignStatus);

public sealed record MemberPackageCheckinItemDto(
    Guid Id,
    string MemberCode,
    string MemberName,
    string CheckinDate,
    string? BranchName,
    string CheckinTime,
    string? CheckoutTime,
    string Status,
    string Type,
    string? TrainerName,
    string Method,
    int DeductedSessions,
    bool IsValid,
    string? Note);

public sealed record AdminMemberPackageDetailDto(
    AdminMemberPackageSummaryDto Package,
    IReadOnlyList<MemberPackageInvoiceItemDto> Invoices,
    string? MemberDateOfBirth = null,
    string? BranchName = null,
    string PackageType = "Standard",
    string? EffectiveEndDate = null,
    decimal VatPercent = 0,
    decimal VatAmount = 0,
    decimal TotalAmountWithVat = 0,
    decimal TotalPaid = 0,
    decimal RemainingDebt = 0,
    MemberPackageCompanyInvoiceDto? CompanyInvoice = null,
    IReadOnlyList<MemberPackageTrainerItemDto>? AssistantTrainers = null,
    MemberPackageFreezeLifecycleDto? FreezeLifecycle = null,
    IReadOnlyList<MemberPackageFreezeHistoryItemDto>? FreezeHistory = null,
    IReadOnlyList<MemberPackageRenewalHistoryItemDto>? RenewalHistory = null,
    MemberPackagePaymentSummaryDto? PaymentSummary = null,
    MemberPackageUsageBenefitsDto? UsageBenefits = null,
    MemberPackageContractHistorySummaryDto? ContractHistorySummary = null,
    IReadOnlyList<MemberPackageCheckinItemDto>? CheckinHistory = null);
