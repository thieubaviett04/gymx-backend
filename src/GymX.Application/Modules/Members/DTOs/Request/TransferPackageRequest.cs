namespace GymX.Application.Modules.Members.DTOs.Request;

public class TransferPackageRequest
{
    public Guid TargetMemberId { get; set; }
    public decimal? TransferFee { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Note { get; set; }
    public string? TicketCode { get; set; }
    public string? NewContractNumber { get; set; }
    public DateOnly? TransferDate { get; set; }
    public string? FeePayer { get; set; }
}
