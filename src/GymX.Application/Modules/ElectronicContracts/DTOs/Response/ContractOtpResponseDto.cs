namespace GymX.Application.Modules.ElectronicContracts.DTOs.Response;

public sealed class ContractOtpResponseDto
{
    public string MaskedEmail { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public int CooldownSeconds { get; set; }
}
