namespace GymX.Application.Modules.PenaltyRules.DTOs.Response;

public record PenaltyRuleViolatorDto(
    Guid ViolationId,
    string ViolationCode,
    string ViolatorType,
    Guid SubjectId,
    string SubjectCode,
    string SubjectName,
    decimal FineAmount,
    DateTime OccurredAt,
    string Status);
