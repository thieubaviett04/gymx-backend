using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetPosCatalog;

public class GetPosCatalogQueryHandler : IRequestHandler<GetPosCatalogQuery, Result<PosCatalogDto>>
{
    private static readonly List<PosCatalogCategoryDto> PredefinedCategories =
    [
        new()
        {
            Category = "DAY_PASS",
            Name = "Vé ngày",
            Items =
            [
                new()
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111101"),
                    Code = "DP-STD",
                    Name = "Vé ngày tiêu chuẩn",
                    Price = 80000m,
                    Category = "DAY_PASS",
                    Icon = "Ticket",
                    Description = "Toàn quyền sử dụng khu tập Gym & Cardio trong ngày"
                },
                new()
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111102"),
                    Code = "DP-VIP",
                    Name = "Vé ngày VIP (Full Access)",
                    Price = 120000m,
                    Category = "DAY_PASS",
                    Icon = "Sparkles",
                    Description = "Khu tập Gym, Cardio, Tủ locker riêng, Khăn & Xông hơi sauna"
                },
                new()
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111103"),
                    Code = "DP-STUDENT",
                    Name = "Vé ngày Học sinh / Sinh viên",
                    Price = 50000m,
                    Category = "DAY_PASS",
                    Icon = "GraduationCap",
                    Description = "Ưu đãi học sinh sinh viên xuất trình thẻ hợp lệ"
                }
            ]
        },
        new()
        {
            Category = "DRINKS",
            Name = "Đồ uống & Nước tăng lực",
            Items =
            [
                new()
                {
                    Id = Guid.Parse("22222222-2222-2222-2222-222222222201"),
                    Code = "DRK-LAVIE",
                    Name = "Nước khoáng LaVie 500ml",
                    Price = 10000m,
                    Category = "DRINKS",
                    Icon = "Droplets",
                    Description = "Nước khoáng thiên nhiên thanh khiết"
                },
                new()
                {
                    Id = Guid.Parse("22222222-2222-2222-2222-222222222202"),
                    Code = "DRK-POCARI",
                    Name = "Nước bù điện giải Pocari Sweat 500ml",
                    Price = 20000m,
                    Category = "DRINKS",
                    Icon = "Zap",
                    Description = "Bổ sung nước và ion khoáng tức thì"
                },
                new()
                {
                    Id = Guid.Parse("22222222-2222-2222-2222-222222222203"),
                    Code = "DRK-REDBULL",
                    Name = "Nước tăng lực Red Bull 250ml",
                    Price = 25000m,
                    Category = "DRINKS",
                    Icon = "Flame",
                    Description = "Tăng cường năng lượng và tỉnh táo"
                },
                new()
                {
                    Id = Guid.Parse("22222222-2222-2222-2222-222222222204"),
                    Code = "DRK-COCOXIM",
                    Name = "Nước dừa tươi CocoXim 330ml",
                    Price = 25000m,
                    Category = "DRINKS",
                    Icon = "CupSoda",
                    Description = "100% nước dừa nguyên chất thanh mát"
                },
                new()
                {
                    Id = Guid.Parse("22222222-2222-2222-2222-222222222205"),
                    Code = "DRK-WHEY-CHOC",
                    Name = "Whey Protein Shake Pha Sẵn (Socola)",
                    Price = 50000m,
                    Category = "DRINKS",
                    Icon = "Milk",
                    Description = "30g Protein phục hồi cơ bắp thơm ngon"
                },
                new()
                {
                    Id = Guid.Parse("22222222-2222-2222-2222-222222222206"),
                    Code = "DRK-WHEY-VAN",
                    Name = "Whey Protein Shake Pha Sẵn (Vani)",
                    Price = 50000m,
                    Category = "DRINKS",
                    Icon = "Milk",
                    Description = "30g Protein phục hồi vị vani dịu ngọt"
                }
            ]
        },
        new()
        {
            Category = "SUPPLEMENTS",
            Name = "Dinh dưỡng thể hình",
            Items =
            [
                new()
                {
                    Id = Guid.Parse("33333333-3333-3333-3333-333333333301"),
                    Code = "SUP-BCAA",
                    Name = "BCAA Amino Energy Lon",
                    Price = 45000m,
                    Category = "SUPPLEMENTS",
                    Icon = "BatteryCharging",
                    Description = "Phục hồi cơ bắp và chống dị hóa"
                },
                new()
                {
                    Id = Guid.Parse("33333333-3333-3333-3333-333333333302"),
                    Code = "SUP-BAR",
                    Name = "Thanh Protein Bar MyProtein 60g",
                    Price = 40000m,
                    Category = "SUPPLEMENTS",
                    Icon = "Cookie",
                    Description = "Bữa phụ giàu đạm tiện lợi nhanh gọn"
                },
                new()
                {
                    Id = Guid.Parse("33333333-3333-3333-3333-333333333303"),
                    Code = "SUP-PRE",
                    Name = "Pre-Workout C4 Shot Pha Sẵn",
                    Price = 55000m,
                    Category = "SUPPLEMENTS",
                    Icon = "Zap",
                    Description = "Bùng nổ sức mạnh trước buổi tập"
                },
                new()
                {
                    Id = Guid.Parse("33333333-3333-3333-3333-333333333304"),
                    Code = "SUP-SAMPLE",
                    Name = "Gói Sample Whey Rule 1",
                    Price = 35000m,
                    Category = "SUPPLEMENTS",
                    Icon = "Package",
                    Description = "1 serving Whey Isolate tinh khiết dùng thử"
                },
                new()
                {
                    Id = Guid.Parse("33333333-3333-3333-3333-333333333305"),
                    Code = "SUP-CREATINE",
                    Name = "Gói Creatine Stick 5g",
                    Price = 20000m,
                    Category = "SUPPLEMENTS",
                    Icon = "Sparkles",
                    Description = "Tăng cơ lực và sức bền chuyên sâu"
                }
            ]
        },
        new()
        {
            Category = "ACCESSORIES",
            Name = "Phụ kiện tập luyện",
            Items =
            [
                new()
                {
                    Id = Guid.Parse("44444444-4444-4444-4444-444444444401"),
                    Code = "ACC-SHAKER",
                    Name = "Bình lắc GymX Shaker 700ml",
                    Price = 85000m,
                    Category = "ACCESSORIES",
                    Icon = "Wine",
                    Description = "Nhựa BPA Free an toàn kèm bi lắc lò xo"
                },
                new()
                {
                    Id = Guid.Parse("44444444-4444-4444-4444-444444444402"),
                    Code = "ACC-BAND",
                    Name = "Dây kháng lực Mini Band GymX",
                    Price = 60000m,
                    Category = "ACCESSORIES",
                    Icon = "Activity",
                    Description = "Hỗ trợ kích hoạt mông đùi hiệu quả cao"
                },
                new()
                {
                    Id = Guid.Parse("44444444-4444-4444-4444-444444444403"),
                    Code = "ACC-GLOVES",
                    Name = "Găng tay Gym GymX thoáng khí",
                    Price = 120000m,
                    Category = "ACCESSORIES",
                    Icon = "Shield",
                    Description = "Đệm lòng bàn tay êm ái chống chai tay"
                },
                new()
                {
                    Id = Guid.Parse("44444444-4444-4444-4444-444444444404"),
                    Code = "ACC-WRAPS",
                    Name = "Quấn cổ tay Wrist Wraps",
                    Price = 90000m,
                    Category = "ACCESSORIES",
                    Icon = "Watch",
                    Description = "Bảo vệ khớp cổ tay khi đẩy tạ nặng"
                },
                new()
                {
                    Id = Guid.Parse("44444444-4444-4444-4444-444444444405"),
                    Code = "ACC-TOWEL",
                    Name = "Khăn tập Gym thể thao GymX Cotton",
                    Price = 50000m,
                    Category = "ACCESSORIES",
                    Icon = "Bookmark",
                    Description = "Khăn 100% cotton thấm hút mồ hôi tối ưu"
                }
            ]
        }
    ];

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
