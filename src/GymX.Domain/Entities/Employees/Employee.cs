using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Contracts;

namespace GymX.Domain.Entities.Employees;

public class Employee : EntityAuditBase, ISoftDelete
{
    public Guid UserId { get; private set; }
    public string EmployeeCode { get; private set; } = string.Empty;
    public string? NationalId { get; private set; }
    public string? Nickname { get; private set; }
    public string? InternalNote { get; private set; }
    public string? Province { get; private set; }
    public string? Ward { get; private set; }
    public string Position { get; private set; } = string.Empty;
    public decimal BaseSalaryRate { get; private set; }
    public DateOnly HiredAt { get; private set; }
    public string EmploymentStatus { get; private set; } = EmployeeStatus.Active;

    public bool IsDeleted { get; set; }
    public DateTime? DeletedDate { get; set; }

    protected Employee() { }

    public static Employee Create(Guid userId, string employeeCode, string position, decimal baseSalaryRate, DateOnly hiredAt, string? nationalId = null, string? nickname = null, string? internalNote = null, string? province = null, string? ward = null)
    {
        return new Employee
        {
            UserId = userId,
            EmployeeCode = employeeCode,
            Position = position,
            BaseSalaryRate = baseSalaryRate,
            HiredAt = hiredAt,
            NationalId = nationalId,
            Nickname = nickname,
            InternalNote = internalNote,
            Province = string.IsNullOrWhiteSpace(province) ? null : province.Trim(),
            Ward = string.IsNullOrWhiteSpace(ward) ? null : ward.Trim(),
            EmploymentStatus = EmployeeStatus.Active
        };
    }

    public void UpdateNationalId(string? nationalId)
    {
        NationalId = nationalId;
    }

    public void UpdateInfo(string position, decimal baseSalaryRate, string? employmentStatus = null, string? nickname = null, string? internalNote = null, string? province = null, string? ward = null)
    {
        Position = position;
        BaseSalaryRate = baseSalaryRate;
        if (nickname is not null)
        {
            Nickname = string.IsNullOrWhiteSpace(nickname) ? null : nickname.Trim();
        }
        if (internalNote is not null)
        {
            InternalNote = string.IsNullOrWhiteSpace(internalNote) ? null : internalNote.Trim();
        }
        if (province is not null)
        {
            Province = string.IsNullOrWhiteSpace(province) ? null : province.Trim();
        }
        if (ward is not null)
        {
            Ward = string.IsNullOrWhiteSpace(ward) ? null : ward.Trim();
        }
        if (!string.IsNullOrWhiteSpace(employmentStatus))
        {
            var upper = employmentStatus.Trim().ToUpperInvariant();
            if (upper == EmployeeStatus.Active || upper == EmployeeStatus.OnLeave || upper == EmployeeStatus.Inactive)
            {
                EmploymentStatus = upper;
            }
        }
    }

    public void UpdateStatus(string status)
    {
        var upper = status.Trim().ToUpperInvariant();
        if (upper == EmployeeStatus.Active || upper == EmployeeStatus.OnLeave || upper == EmployeeStatus.Inactive)
        {
            EmploymentStatus = upper;
        }
    }

    public void UpdateInternalNote(string? internalNote)
    {
        InternalNote = string.IsNullOrWhiteSpace(internalNote) ? null : internalNote.Trim();
    }

    public void Restore(string position, decimal baseSalaryRate, DateOnly hiredAt)
    {
        IsDeleted = false;
        DeletedDate = null;
        Position = position;
        BaseSalaryRate = baseSalaryRate;
        HiredAt = hiredAt;
        EmploymentStatus = EmployeeStatus.Active;
    }

    public void SoftDelete()
    {
        IsDeleted = true;
        DeletedDate = DateTime.UtcNow;
        EmploymentStatus = EmployeeStatus.Inactive;
    }

    public void Terminate()
    {
        EmploymentStatus = EmployeeStatus.Inactive;
    }
}
