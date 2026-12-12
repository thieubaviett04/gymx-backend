using GymX.Domain.Common.Models;

namespace GymX.Application.Modules.Trainers.DTOs.Response;

public sealed record TrainerClientSummaryDto(
    Guid Id,
    string ContractNumber,
    Guid MemberId,
    string MemberCode,
    string MemberName,
    string? MemberPhone,
    string? MemberAvatarUrl,
    Guid PackageId,
    string PackageCode,
    string PackageName,
    string Status,
    DateOnly StartDate,
    DateOnly EndDate,
    DateOnly? FrozenUntil,
    int TotalSessions,
    int UsedSessions,
    int RemainingSessions,
    int DaysRemaining,
    bool IsPrimaryTrainer,
    string? Note
);

public sealed record TrainerClientsPageDto(
    PagedResult<TrainerClientSummaryDto> Paged,
    int ActiveContractsCount,
    int LowSessionsCount,
    int CompletedSessionsThisMonth
);

public sealed record TrainerSessionHistoryItemDto(
    Guid Id,
    DateOnly SessionDate,
    DateTime CompletedAt,
    string TrainerName,
    string? Notes,
    string Status
);

public sealed record TrainerClientDetailDto(
    TrainerClientSummaryDto Contract,
    DateOnly? MemberDateOfBirth,
    string? MemberGender,
    string? MemberEmail,
    string? MemberHealthNote,
    string? BranchName,
    string? PrimaryTrainerName,
    IReadOnlyList<TrainerSessionHistoryItemDto> SessionHistory
);

public sealed record TrainerOverviewDto(
    int ActiveClientsCount,
    int TotalClientsCount,
    int LowSessionsClientsCount,
    int CompletedSessionsThisMonth,
    int? TargetSessionsThisMonth,
    IReadOnlyList<TrainerClientSummaryDto> PriorityClients
);

public sealed record CompletePtSessionResultDto(
    Guid SessionId,
    Guid MemberPackageId,
    DateOnly SessionDate,
    int TotalSessions,
    int UsedSessions,
    int RemainingSessions
);

public sealed record TrainerDocumentListItemDto(
    Guid Id,
    Guid TrainerId,
    string TrainerName,
    string EmployeeCode,
    string? TrainerAvatarUrl,
    string DocumentType,
    string DocumentTypeLabel,
    string DocumentName,
    string? IssuingOrganization,
    string? DocumentNumber,
    DateOnly? IssuedDate,
    DateOnly? ExpiryDate,
    string FileUrl,
    string VerificationStatus,
    Guid? VerifiedBy,
    string? VerifiedByName,
    DateTime? VerifiedAt,
    string? RejectionReason,
    DateTime CreatedAt
);

public sealed record TrainerDocumentsPageDto(
    PagedResult<TrainerDocumentListItemDto> Paged,
    int PendingCount,
    int VerifiedCount,
    int RejectedCount
);
