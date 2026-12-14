namespace GymX.Application.Modules.ElectronicContracts.DTOs.Request;

public sealed class SignElectronicContractRequest
{
    public string OtpCode { get; set; } = string.Empty;
    public string SignatureImageBase64 { get; set; } = string.Empty;
    public bool AcceptedTerms { get; set; }
}
