namespace GymX.Application.Modules.ContractFreezes.DTOs.Request;

public class FreezePackageRequest
{
    public int FreezeDays { get; set; }
    public string? Reason { get; set; }
    public string? Note { get; set; }
    public string? TicketCode { get; set; }
    public DateOnly? FreezeStartDate { get; set; }
    public decimal? FreezeFee { get; set; }
    public string? PaymentMethod { get; set; }
    public int FreezeMonths { get; set; }
    public DateOnly? ResumeDate { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public bool PriceIncludesVat { get; set; }
    public decimal? PaidAmount { get; set; }
    public bool ActivateImmediately { get; set; } = true;
    public Guid? SalesEmployeeId { get; set; }
}
