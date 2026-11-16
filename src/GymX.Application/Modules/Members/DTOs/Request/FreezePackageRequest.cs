namespace GymX.Application.Modules.Members.DTOs.Request;

public class FreezePackageRequest
{
    public int FreezeDays { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Note { get; set; }
}
