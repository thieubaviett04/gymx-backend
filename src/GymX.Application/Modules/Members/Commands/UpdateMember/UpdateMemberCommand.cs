using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.UpdateMember;

public record UpdateMemberCommand(
    Guid MemberId,
    string? FullName = null,
    string? PhoneNumber = null,
    DateOnly? DateOfBirth = null,
    string? Gender = null,
    string? Address = null,
    string? EmergencyContactName = null,
    string? EmergencyContactPhone = null,
    string? HealthNote = null) : IRequest<Result<MemberDetailDto>>
{
    public static UpdateMemberCommand FromRequest(Guid memberId, UpdateMemberProfileRequest req) => new(
        memberId,
        string.IsNullOrWhiteSpace(req.FullName) ? null : req.FullName.Trim(),
        string.IsNullOrWhiteSpace(req.PhoneNumber) ? null : req.PhoneNumber.Trim(),
        req.DateOfBirth,
        string.IsNullOrWhiteSpace(req.Gender) ? null : req.Gender.Trim().ToUpperInvariant(),
        string.IsNullOrWhiteSpace(req.Address) ? null : req.Address.Trim(),
        string.IsNullOrWhiteSpace(req.EmergencyContactName) ? null : req.EmergencyContactName.Trim(),
        string.IsNullOrWhiteSpace(req.EmergencyContactPhone) ? null : req.EmergencyContactPhone.Trim(),
        string.IsNullOrWhiteSpace(req.HealthNote) ? null : req.HealthNote.Trim());
}
