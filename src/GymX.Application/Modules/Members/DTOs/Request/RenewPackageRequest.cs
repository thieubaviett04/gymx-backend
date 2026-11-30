namespace GymX.Application.Modules.Members.DTOs.Request;

public class RenewPackageRequest
{
    public Guid? PackageId { get; set; }
    public int? ExtensionDays { get; set; }
    public int? AdditionalSessions { get; set; }
    public decimal Price { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Note { get; set; }
}
