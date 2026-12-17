namespace GymX.Domain.Constants;

public static class EmployeePosition
{
    public const string Receptionist = "RECEPTIONIST";
    public const string Trainer = "TRAINER";

    public static string GetDisplayName(string? position)
    {
        if (string.IsNullOrWhiteSpace(position))
        {
            return "Nhân sự";
        }

        return position.Trim().ToUpperInvariant() switch
        {
            Trainer or "PT" => "Huấn luyện viên",
            Receptionist => "Lễ tân",
            _ => position.Trim()
        };
    }
}
