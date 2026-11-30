namespace GymX.Application.Modules.Members.DTOs.Request;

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
}
