namespace GymX.Application.Modules.Employees.DTOs.Response;

public class EmployeeLookupDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Nickname { get; set; }
    public string Position { get; set; } = string.Empty;
    public string EmploymentStatus { get; set; } = string.Empty;
    public Guid? TrainerId { get; set; }
    public decimal? TrainerPricePerSession { get; set; }
}
