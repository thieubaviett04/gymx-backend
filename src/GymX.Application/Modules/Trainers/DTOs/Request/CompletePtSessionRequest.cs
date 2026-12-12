namespace GymX.Application.Modules.Trainers.DTOs.Request;

public class CompletePtSessionRequest
{
    public DateOnly? SessionDate { get; set; }
    public string? Notes { get; set; }
}
