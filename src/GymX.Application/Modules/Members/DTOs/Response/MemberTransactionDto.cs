namespace GymX.Application.Modules.Members.DTOs.Response;

public class MemberTransactionDto
{
    public Guid Id { get; set; }
    public string InvoiceCode { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? Description { get; set; }
    public string? PaymentMethod { get; set; }
    public string CreatedAt { get; set; } = string.Empty;
    public string? StaffName { get; set; }
}
