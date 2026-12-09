namespace GymX.Application.Modules.ContractTransfers.DTOs.Response;

public sealed class TransferPreviewDto
{
    public Guid MemberPackageId { get; set; }
    public decimal SourcePaidAmount { get; set; }
    public decimal UsedValue { get; set; }
    public decimal RemainingValue { get; set; }
    public int RemainingDays { get; set; }
    public int? RemainingSessions { get; set; }
    public decimal RemainingDebt { get; set; }
    public bool IsPtPackage { get; set; }
    public Guid? SourceTrainerId { get; set; }
    public string? SourceTrainerName { get; set; }
    public decimal SourceTrainerPricePerSession { get; set; }
    public decimal TargetTrainerPricePerSession { get; set; }
    public decimal TrainerUpgradeFee { get; set; }
    public bool RequireSequential { get; set; }
    public List<SequentialPackageOptionDto> SequentialPackages { get; set; } = [];
}
