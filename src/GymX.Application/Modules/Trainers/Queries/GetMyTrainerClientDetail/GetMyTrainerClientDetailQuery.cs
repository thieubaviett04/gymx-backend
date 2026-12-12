using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Trainers.Queries.GetMyTrainerClientDetail;

public sealed record GetMyTrainerClientDetailQuery(Guid MemberPackageId) : IRequest<Result<TrainerClientDetailDto>>;
