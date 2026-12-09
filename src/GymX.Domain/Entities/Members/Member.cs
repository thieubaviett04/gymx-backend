using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Contracts;

namespace GymX.Domain.Entities.Members;

public class Member : EntityAuditBase, ISoftDelete
{
    public Guid UserId { get; private set; }
    public string MemberCode { get; private set; } = string.Empty;
    public DateOnly JoinDate { get; private set; }
    public string? EmergencyContactName { get; private set; }
    public string? EmergencyContactPhone { get; private set; }
    public string? EmergencyContactRelation { get; private set; }
    public string? HealthNote { get; private set; }
    public string? NationalId { get; private set; }
    public string? Province { get; private set; }
    public string? Ward { get; private set; }
    public string? CustomerSource { get; private set; }
    public Guid? AssignedEmployeeId { get; private set; }
    public Guid? ReferredByMemberId { get; private set; }
    public string MemberStatus { get; private set; } = Constants.MemberStatus.Active;
    public int ViolationCount { get; private set; }
    public string CurrentViolationPolicy { get; private set; } = MemberViolationPolicy.None;

    public bool IsDeleted { get; set; }
    public DateTime? DeletedDate { get; set; }

    protected Member() { }

    public static Member Create(
        Guid userId,
        string memberCode,
        DateOnly joinDate,
        string? emergencyContactName = null,
        string? emergencyContactPhone = null,
        string? healthNote = null,
        string? nationalId = null,
        string? customerSource = null,
        Guid? assignedEmployeeId = null,
        Guid? referredByMemberId = null,
        string? province = null,
        string? ward = null,
        string? emergencyContactRelation = null)
    {
        return new Member
        {
            UserId = userId,
            MemberCode = memberCode,
            JoinDate = joinDate,
            EmergencyContactName = emergencyContactName,
            EmergencyContactPhone = emergencyContactPhone,
            EmergencyContactRelation = emergencyContactRelation,
            HealthNote = healthNote,
            NationalId = nationalId,
            Province = province,
            Ward = ward,
            CustomerSource = customerSource,
            AssignedEmployeeId = assignedEmployeeId,
            ReferredByMemberId = referredByMemberId,
            MemberStatus = Constants.MemberStatus.Active
        };
    }

    public void UpdateProfile(string? emergencyContactName, string? emergencyContactPhone, string? healthNote)
    {
        EmergencyContactName = emergencyContactName;
        EmergencyContactPhone = emergencyContactPhone;
        HealthNote = healthNote;
    }

    public void UpdatePartialProfile(
        string? emergencyContactName,
        string? emergencyContactPhone,
        string? healthNote,
        string? nationalId = null,
        string? customerSource = null,
        Guid? assignedEmployeeId = null,
        Guid? referredByMemberId = null,
        string? province = null,
        string? ward = null,
        string? emergencyContactRelation = null)
    {
        if (emergencyContactName is not null)
        {
            EmergencyContactName = emergencyContactName.Trim();
        }

        if (emergencyContactPhone is not null)
        {
            EmergencyContactPhone = emergencyContactPhone.Trim();
        }

        if (emergencyContactRelation is not null)
        {
            EmergencyContactRelation = string.IsNullOrWhiteSpace(emergencyContactRelation) ? null : emergencyContactRelation.Trim();
        }

        if (healthNote is not null)
        {
            HealthNote = healthNote.Trim();
        }

        if (nationalId is not null)
        {
            NationalId = string.IsNullOrWhiteSpace(nationalId) ? null : nationalId.Trim();
        }

        if (province is not null)
        {
            Province = string.IsNullOrWhiteSpace(province) ? null : province.Trim();
        }

        if (ward is not null)
        {
            Ward = string.IsNullOrWhiteSpace(ward) ? null : ward.Trim();
        }

        if (customerSource is not null)
        {
            CustomerSource = string.IsNullOrWhiteSpace(customerSource) ? null : customerSource.Trim().ToUpperInvariant();
        }

        if (assignedEmployeeId.HasValue)
        {
            AssignedEmployeeId = assignedEmployeeId == Guid.Empty ? null : assignedEmployeeId;
        }

        if (referredByMemberId.HasValue)
        {
            ReferredByMemberId = referredByMemberId == Guid.Empty ? null : referredByMemberId;
        }
    }

    public void ChangeStatus(string status)
    {
        var upper = status.Trim().ToUpperInvariant();
        if (upper == Constants.MemberStatus.Active || upper == Constants.MemberStatus.Inactive || upper == Constants.MemberStatus.Suspended)
        {
            MemberStatus = upper;
        }
    }

    public void Suspend()
    {
        MemberStatus = Constants.MemberStatus.Suspended;
    }

    public void Deactivate()
    {
        MemberStatus = Constants.MemberStatus.Inactive;
    }

    public void Reactivate()
    {
        MemberStatus = Constants.MemberStatus.Active;
    }

    public int RecordApprovedViolation(string appliedPolicy)
    {
        ViolationCount++;
        CurrentViolationPolicy = appliedPolicy.Trim().ToUpperInvariant();
        return ViolationCount;
    }

    public void ClearViolationPenalty()
    {
        CurrentViolationPolicy = MemberViolationPolicy.None;
    }

    public int GetNextViolationCount() => ViolationCount + 1;

    public string ResolveNextSuggestedPolicy() =>
        MemberViolationPolicy.ResolveEscalatedPolicy(ViolationCount);
}
