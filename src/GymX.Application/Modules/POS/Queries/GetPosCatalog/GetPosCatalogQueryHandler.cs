using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetPosCatalog;

public class GetPosCatalogQueryHandler : IRequestHandler<GetPosCatalogQuery, Result<PosCatalogDto>>
{
    // Tạm thời bỏ nhóm bán lẻ, giữ 2 loại vé lẻ: Vé ngày (40k) và Vé tập thử 2h (miễn phí).
    private static readonly List<PosCatalogCategoryDto> PredefinedCategories =
    [
        new()
        {
            Category = "DAY_PASS",
            Name = "Vé ngày & Tập thử",
            Items =
            [
                new()
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
                    Code = "DP-STD",
                    Name = "Vé ngày",
                    Price = 40000m,
                    Category = "DAY_PASS",
                    Icon = "Ticket",
                    Description = "Toàn quyền sử dụng khu tập Gym & Cardio trong ngày"
                },
                new()
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
                    Code = "DP-TRIAL",
                    Name = "Vé tập thử 2h",
                    Price = 0m,
                    Category = "DAY_PASS",
                    Icon = "Clock",
                    Description = "Vé trải nghiệm tập thử tại phòng gym trong 2 giờ"
                }
            ]
        }
    ];

    public static PosCatalogItemDto? FindDayPassItem(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var normalized = code.Trim();
        return PredefinedCategories
            .SelectMany(c => c.Items)
            .FirstOrDefault(i => string.Equals(i.Code, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public Task<Result<PosCatalogDto>> Handle(GetPosCatalogQuery request, CancellationToken cancellationToken)
    {
        var allItems = PredefinedCategories.SelectMany(c => c.Items).ToList();

        var catalog = new PosCatalogDto
        {
            Categories = PredefinedCategories,
            Items = allItems
        };

        return Task.FromResult(Result.Success(catalog));
    }
}
