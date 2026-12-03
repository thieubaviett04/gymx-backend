namespace GymX.Application.Modules.Employees.DTOs.Request;

public class UpdateEmployeeRequest
{
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Gender { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? Province { get; set; }
    public string? Ward { get; set; }
    public string Position { get; set; } = string.Empty;
    public decimal BaseSalaryRate { get; set; }
    public string? EmploymentStatus { get; set; }
    public string? Nickname { get; set; }
    public string? InternalNote { get; set; }

    public Guid? SpecializationId { get; set; }
    public short? ExperienceYears { get; set; }
    public decimal? PricePerSession { get; set; }
    public string? Description { get; set; }
}
