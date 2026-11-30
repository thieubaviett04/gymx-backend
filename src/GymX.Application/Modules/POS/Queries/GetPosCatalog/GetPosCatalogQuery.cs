using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetPosCatalog;

public record GetPosCatalogQuery : IRequest<Result<PosCatalogDto>>;
