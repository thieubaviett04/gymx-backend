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
    public List<PosCheckoutItemRequest>? Items { get; set; }
    public string CustomerType { get; set; } = "GUEST";
    public Guid? MemberId { get; set; }
    public string? GuestName { get; set; }
    public string? GuestPhone { get; set; }
    public string? TicketTypeCode { get; set; }
    public DateOnly? TicketDate { get; set; }
    public int Quantity { get; set; } = 1;
    public bool IsGrouped { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public bool PriceIncludesVat { get; set; }
    public string PaymentMethod { get; set; } = "CASH";
    public string? Note { get; set; }
    public Guid? SalesEmployeeId { get; set; }
}

public class CancelDayTicketRequest
{
    public string? Reason { get; set; }
}

public class PayDayTicketRequest
{
    public string PaymentMethod { get; set; } = "VIETQR";
}
