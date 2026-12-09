namespace GymX.Application.Modules.ContractTransfers.DTOs.Request;

public class TransferPackageRequest
{
    public Guid TargetMemberId { get; set; }
    public decimal? TransferFee { get; set; }
    public string? PaymentMethod { get; set; }
    public string? TicketCode { get; set; }
    public string? NewContractNumber { get; set; }
    public DateOnly? TransferDate { get; set; }
    public DateOnly? NewStartDate { get; set; }
    public string? FeePayer { get; set; }
    public Guid? SequentialPackageId { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public bool PriceIncludesVat { get; set; }
    public decimal? PaidAmount { get; set; }
    public bool ActivateImmediately { get; set; } = true;
    public Guid? SalesEmployeeId { get; set; }
    public Guid? TrainerId { get; set; }
}
