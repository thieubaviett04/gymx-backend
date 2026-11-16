namespace GymX.Application.Modules.Members.DTOs.Request;

public class RegisterMemberPackageRequest
{
    public Guid PackageId { get; set; }
    public DateOnly? StartDate { get; set; }
    public decimal? Price { get; set; }
    public decimal? CustomPrice { get; set; }
    public string? PaymentMethod { get; set; }
    public string? Note { get; set; }

    public decimal? EffectivePrice => Price ?? CustomPrice;
}

public class RegisterPackageRequest : RegisterMemberPackageRequest
{
}
