namespace GymX.Application.Modules.Members.DTOs.Request;

public class FreezePackageRequest
{
    public int FreezeDays { get; set; }
    public string? Reason { get; set; }
    public string? Note { get; set; }
    public string? TicketCode { get; set; }
    public DateOnly? FreezeStartDate { get; set; }
    public decimal? FreezeFee { get; set; }
    public string? PaymentMethod { get; set; }
}
