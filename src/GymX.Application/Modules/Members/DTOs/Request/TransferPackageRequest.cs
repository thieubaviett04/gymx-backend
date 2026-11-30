namespace GymX.Application.Modules.Members.DTOs.Request;

public class TransferPackageRequest
{
    public Guid TargetMemberId { get; set; }
    public decimal? TransferFee { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Note { get; set; }
}
