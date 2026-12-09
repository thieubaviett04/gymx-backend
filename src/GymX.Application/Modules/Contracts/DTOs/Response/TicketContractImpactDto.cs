namespace GymX.Application.Modules.Contracts.DTOs.Response;

public sealed class TicketContractImpactDto
{
    public string? PackageName { get; set; }
    public string? ContractNumber { get; set; }
    public string? PreviousStartDate { get; set; }
    public string? NewStartDate { get; set; }
    public string? PreviousEndDate { get; set; }
    public string? NewEndDate { get; set; }
    public int? PreviousTotalSessions { get; set; }
    public int? NewTotalSessions { get; set; }
    public decimal? PreviousTotalAmount { get; set; }
    public decimal? NewTotalAmount { get; set; }
    public decimal? PreviousRemainingDebt { get; set; }
    public decimal? NewRemainingDebt { get; set; }
    public string? PreviousStatus { get; set; }
    public string? NewStatus { get; set; }
}
