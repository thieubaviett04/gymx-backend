namespace GymX.Application.Modules.Members.DTOs.Request;

public class RegisterMemberPackageRequest
{
    public Guid PackageId { get; set; }
    public DateOnly? StartDate { get; set; }
    public decimal? Price { get; set; }
    public decimal? CustomPrice { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Note { get; set; }
    public Guid? TrainerId { get; set; }
    public string? ContractNumber { get; set; }
    public DateOnly? ContractDate { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public int BonusMonths { get; set; }
    public int BonusDays { get; set; }
    public int BonusSessions { get; set; }
    public string? CouponCode { get; set; }
    public string? PromotionName { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public Guid? CreatorEmployeeId { get; set; }
    public DateOnly? CustomerSignedDate { get; set; }
    public string? Terms { get; set; }

    public decimal? EffectivePrice => Price ?? CustomPrice;
}

public class RegisterPackageRequest : RegisterMemberPackageRequest
{
}
