namespace GymX.Application.Modules.Contracts.DTOs.Request;

public sealed class UpdateMemberPackageRequest
{
    public Guid? NewPackageId { get; set; }
    public DateOnly? StartDate { get; set; }
    public Guid? TrainerId { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public DateOnly? ContractDate { get; set; }
    public DateOnly? CustomerSignedDate { get; set; }
    public int? BonusMonths { get; set; }
    public int? BonusDays { get; set; }
    public int? BonusSessions { get; set; }
    public decimal? DiscountAmount { get; set; }
    public decimal? DiscountPercent { get; set; }
    public bool? ApplyVat { get; set; }
    public decimal? VatPercent { get; set; }
    public string? PaymentMethod { get; set; }
    public string? CouponCode { get; set; }
    public string? PromotionName { get; set; }
    public string? Note { get; set; }
    public string? Terms { get; set; }
}
