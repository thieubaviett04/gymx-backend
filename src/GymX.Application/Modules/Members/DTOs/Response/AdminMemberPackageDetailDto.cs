namespace GymX.Application.Modules.Members.DTOs.Response;

public sealed record MemberPackageInvoiceItemDto(
    Guid InvoiceId,
    string InvoiceNumber,
    string ReferenceType,
    decimal Amount,
    string Status,
    string? PaymentMethod,
    DateTime IssuedAt,
    DateTime? PaidAt);

public sealed record AdminMemberPackageDetailDto(
    AdminMemberPackageSummaryDto Package,
    IReadOnlyList<MemberPackageInvoiceItemDto> Invoices);

