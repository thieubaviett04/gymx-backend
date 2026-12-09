namespace GymX.Application.Modules.Contracts.DTOs.Response;

public sealed class TicketInvoiceItemDto
{
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? PaymentMethod { get; set; }
    public DateTime IssuedAt { get; set; }
}
