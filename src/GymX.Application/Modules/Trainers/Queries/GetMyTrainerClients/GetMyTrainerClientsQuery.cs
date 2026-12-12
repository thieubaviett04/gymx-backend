using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetMyTrainerClients;

public sealed record GetMyTrainerClientsQuery(
    string? Search = null,
    string? Status = null,
    int PageIndex = 1,
    int PageSize = 10) : IRequest<Result<TrainerClientsPageDto>>;
