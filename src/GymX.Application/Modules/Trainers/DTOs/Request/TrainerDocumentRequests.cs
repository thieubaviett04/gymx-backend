namespace GymX.Application.Modules.Trainers.DTOs.Request;

public sealed record CreateMyTrainerDocumentRequest(
    string DocumentType,
    string DocumentName,
    string IssuingOrganization,
    string? DocumentNumber,
    DateOnly? IssuedDate,
    DateOnly? ExpiryDate,
    string FileUrl
);

public sealed record CreateAdminTrainerDocumentRequest(
    Guid TrainerId,
    string DocumentType,
    string DocumentName,
    string IssuingOrganization,
    string? DocumentNumber,
    DateOnly? IssuedDate,
    DateOnly? ExpiryDate,
    string FileUrl
);

public sealed record ReviewTrainerDocumentRequest(
    bool Approve,
    string? RejectionReason
);
