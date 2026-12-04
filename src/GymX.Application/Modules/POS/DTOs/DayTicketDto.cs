namespace GymX.Application.Modules.POS.DTOs;

public class DayTicketDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string CustomerType { get; set; } = "GUEST";
    public Guid? MemberId { get; set; }
    public string? MemberCode { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? CustomerEmail { get; set; }
    public string? GuestName { get; set; }
    public string? GuestPhone { get; set; }
    public string TicketTypeCode { get; set; } = string.Empty;
    public string TicketTypeName { get; set; } = string.Empty;
    public int Quantity { get; set; } = 1;
    public bool IsGrouped { get; set; }
    public decimal UnitPrice { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public bool PriceIncludesVat { get; set; }
    public decimal PriceAtPurchase { get; set; }
    public string PaymentMethod { get; set; } = "CASH";
    public Guid? InvoiceId { get; set; }
    public string? InvoiceNumber { get; set; }
    public string? InvoiceStatus { get; set; }
    public DateOnly TicketDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? UsedAt { get; set; }
    public string? SoldByName { get; set; }
    public Guid SoldBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CancelledByName { get; set; }
    public string? Note { get; set; }
}
