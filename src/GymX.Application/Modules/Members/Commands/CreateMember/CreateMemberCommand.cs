using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.CreateMember;

public record CreateMemberCommand(
    string FullName,
    string? Email,
    string PhoneNumber,
    string? Gender = null,
    DateOnly? DateOfBirth = null,
    string? Address = null,
    string? EmergencyContactName = null,
    string? EmergencyContactPhone = null,
    string? HealthNote = null,
    string? NationalId = null,
    string? CustomerSource = null,
    Guid? AssignedEmployeeId = null,
    Guid? ReferredByMemberId = null,
    string? Province = null,
    string? Ward = null,
    string? EmergencyContactRelation = null) : IRequest<Result<MemberDetailDto>>
{
    public static CreateMemberCommand FromRequest(CreateMemberRequest req) => new(
        req.FullName.Trim(),
        string.IsNullOrWhiteSpace(req.Email) ? null : req.Email.Trim().ToLowerInvariant(),
        req.PhoneNumber.Trim(),
        string.IsNullOrWhiteSpace(req.Gender) ? null : req.Gender.Trim().ToUpperInvariant(),
        req.DateOfBirth,
        string.IsNullOrWhiteSpace(req.Address) ? null : req.Address.Trim(),
        string.IsNullOrWhiteSpace(req.EmergencyContactName) ? null : req.EmergencyContactName.Trim(),
        string.IsNullOrWhiteSpace(req.EmergencyContactPhone) ? null : req.EmergencyContactPhone.Trim(),
        string.IsNullOrWhiteSpace(req.HealthNote) ? null : req.HealthNote.Trim(),
        string.IsNullOrWhiteSpace(req.NationalId) ? null : req.NationalId.Trim(),
        string.IsNullOrWhiteSpace(req.CustomerSource) ? null : req.CustomerSource.Trim().ToUpperInvariant(),
        req.AssignedEmployeeId,
        req.ReferredByMemberId,
        string.IsNullOrWhiteSpace(req.Province) ? null : req.Province.Trim(),
        string.IsNullOrWhiteSpace(req.Ward) ? null : req.Ward.Trim(),
        string.IsNullOrWhiteSpace(req.EmergencyContactRelation) ? null : req.EmergencyContactRelation.Trim());
}
