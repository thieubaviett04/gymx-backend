using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Commands.CompletePtSession;

public sealed record CompletePtSessionCommand(
    Guid MemberPackageId,
    DateOnly? SessionDate,
    string? Notes) : IRequest<Result<CompletePtSessionResultDto>>;
