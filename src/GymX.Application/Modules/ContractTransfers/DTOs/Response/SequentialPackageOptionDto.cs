namespace GymX.Application.Modules.ContractTransfers.DTOs.Response;

public sealed class SequentialPackageOptionDto
{
    public Guid MemberPackageId { get; set; }
    public string? ContractNumber { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string EndDate { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid? TrainerId { get; set; }
    public string? TrainerName { get; set; }
    public bool MatchesTrainer { get; set; }
}
