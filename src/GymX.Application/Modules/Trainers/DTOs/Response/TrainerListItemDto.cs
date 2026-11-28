namespace GymX.Application.Modules.Trainers.DTOs.Response;

public class TrainerListItemDto
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? AvatarUrl { get; set; }
    public string SpecializationName { get; set; } = string.Empty;
    public short ExperienceYears { get; set; }
    public decimal RatingAvg { get; set; }
    public int RatingCount { get; set; }
    public decimal PricePerSession { get; set; }
    public string? Description { get; set; }
    public TrainerUserDto User => new() { FullName = FullName, Email = Email, PhoneNumber = PhoneNumber, AvatarUrl = AvatarUrl };
}

public class TrainerUserDto
{
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
}
