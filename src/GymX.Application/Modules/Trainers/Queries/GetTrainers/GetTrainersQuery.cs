using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetTrainers;

public record GetTrainersQuery(string? Search = null) : IRequest<Result<List<TrainerListItemDto>>>;
