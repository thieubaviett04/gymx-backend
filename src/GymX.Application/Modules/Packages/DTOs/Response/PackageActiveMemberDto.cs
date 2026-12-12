namespace GymX.Application.Modules.Packages.DTOs.Response;

public record PackageActiveMemberDto(
    Guid MemberPackageId,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    string? PhoneNumber,
    string? ContractNumber,
    string StartDate,
    string EndDate,
    int? TotalSessions,
    int UsedSessions,
    int? RemainingSessions,
    string Status);
