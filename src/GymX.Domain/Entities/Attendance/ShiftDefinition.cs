using GymX.Domain.Common.Models;
using GymX.Domain.Constants;

namespace GymX.Domain.Entities.Attendance;

public class ShiftDefinition : EntityAuditBase
{
    public string Name { get; private set; } = string.Empty;
    public string? Code { get; private set; }
    public TimeOnly StartTime { get; private set; }
    public TimeOnly EndTime { get; private set; }
    public int MaxEmployees { get; private set; } = 5;
    public string? Color { get; private set; }
    public string Status { get; private set; } = "ACTIVE";

    protected ShiftDefinition() { }

    public static ShiftDefinition Create(string name, TimeOnly startTime, TimeOnly endTime, int maxEmployees = 5, string? code = null, string? color = null)
    {
        return new ShiftDefinition
        {
            Name = name,
            StartTime = startTime,
            EndTime = endTime,
            MaxEmployees = maxEmployees,
            Code = code,
            Color = color,
            Status = "ACTIVE"
        };
    }

    public void Deactivate()
    {
        Status = "INACTIVE";
    }

    public void UpdateMaxEmployees(int maxEmployees)
    {
        MaxEmployees = maxEmployees;
    }
}
