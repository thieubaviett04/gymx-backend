namespace GymX.Application.Modules.ContractCancellations.DTOs.Response;

public sealed class CancelPreviewDto
{
    public Guid MemberPackageId { get; set; }
    public decimal PackagePrice { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal UsedValue { get; set; }
    public decimal RemainingDebt { get; set; }
    public string CurrentStatus { get; set; } = string.Empty;
}
