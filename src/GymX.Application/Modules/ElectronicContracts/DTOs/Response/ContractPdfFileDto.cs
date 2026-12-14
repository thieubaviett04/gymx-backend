namespace GymX.Application.Modules.ElectronicContracts.DTOs.Response;

public sealed class ContractPdfFileDto
{
    public byte[] FileBytes { get; set; } = [];
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/pdf";
}
