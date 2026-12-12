using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetMyTrainerOverview;

public sealed record GetMyTrainerOverviewQuery : IRequest<Result<TrainerOverviewDto>>;
