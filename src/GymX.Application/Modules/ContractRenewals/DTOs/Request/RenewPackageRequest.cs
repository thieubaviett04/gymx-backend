namespace GymX.Application.Modules.ContractRenewals.DTOs.Request;

public class RenewPackageRequest
{
    public Guid? PackageId { get; set; }
    public int? ExtensionDays { get; set; }
    public int? AdditionalSessions { get; set; }
    public decimal Price { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Note { get; set; }
    public string? TicketCode { get; set; }
    public string? RenewalType { get; set; }
    public int? ExtensionMonths { get; set; }
    public DateOnly? ExtensionDate { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public bool PriceIncludesVat { get; set; }
    public DateOnly? NewEndDate { get; set; }
    public decimal? PaidAmount { get; set; }
    public bool ActivateImmediately { get; set; } = true;
}
