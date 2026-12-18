using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Packages;
using GymX.Domain.Contracts;

namespace GymX.Domain.Entities.Packages;

public class Promotion : EntityAuditBase, ISoftDelete
{
    public string Name { get; private set; } = string.Empty;
    public string DiscountType { get; private set; } = PromotionDiscountType.Fixed;
    public decimal DiscountValue { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsDeleted { get; set; }
    public DateTime? DeletedDate { get; set; }

    protected Promotion() { }

    public static Promotion Create(string name, string discountType, decimal discountValue)
    {
        var normalizedType = PromotionDiscountType.Normalize(discountType);
        return new Promotion
        {
            Name = name.Trim(),
            DiscountType = normalizedType,
            DiscountValue = Math.Max(0m, discountValue),
            IsActive = true
        };
    }

    public void SoftDelete()
    {
        IsActive = false;
        IsDeleted = true;
        DeletedDate = DateTime.UtcNow;
    }
}
