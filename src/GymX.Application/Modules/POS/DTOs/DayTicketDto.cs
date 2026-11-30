namespace GymX.Application.Modules.POS.DTOs;

public class DayTicketDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string? GuestName { get; set; }
    public string? GuestPhone { get; set; }
    public Guid? MemberId { get; set; }
    public DateOnly TicketDate { get; set; }
    public decimal PriceAtPurchase { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? UsedAt { get; set; }
    public string? SoldByName { get; set; }
    public Guid SoldBy { get; set; }
}
