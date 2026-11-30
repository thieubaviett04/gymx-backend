namespace GymX.Application.Modules.POS.DTOs;

public class PosCheckoutItemRequest
{
    public string ItemCode { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class PosCheckoutRequest
{
    public List<PosCheckoutItemRequest> Items { get; set; } = [];
    public string CustomerType { get; set; } = "GUEST";
    public Guid? MemberId { get; set; }
    public string? GuestName { get; set; }
    public string? GuestPhone { get; set; }
    public string PaymentMethod { get; set; } = "CASH";
    public string? Note { get; set; }
}
