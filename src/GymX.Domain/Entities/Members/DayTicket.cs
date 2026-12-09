using GymX.Domain.Common.Models;
using GymX.Domain.Constants;

namespace GymX.Domain.Entities.Members;

public class DayTicket : EntityAuditBase
{
    public string TicketCode { get; private set; } = string.Empty;
    public string CustomerType { get; private set; } = "GUEST";
    public Guid? MemberId { get; private set; }
    public string? GuestName { get; private set; }
    public string? GuestPhone { get; private set; }
    public string TicketTypeCode { get; private set; } = "DP-STD";
    public string TicketTypeName { get; private set; } = "Vé ngày tiêu chuẩn";
    public int Quantity { get; private set; } = 1;
    public bool IsGrouped { get; private set; }
    public decimal UnitPrice { get; private set; }
    public bool ApplyVat { get; private set; }
    public decimal VatPercent { get; private set; }
    public decimal VatAmount { get; private set; }
    public bool PriceIncludesVat { get; private set; }
    public decimal PriceAtPurchase { get; private set; }
    public string PaymentMethod { get; private set; } = "CASH";
    public Guid? InvoiceId { get; private set; }
    public Guid SoldBy { get; private set; }
    public string? SoldByName { get; private set; }
    public DateOnly TicketDate { get; private set; }
    public string Status { get; private set; } = TicketStatus.Active;
    public DateTime? UsedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public string? CancelReason { get; private set; }
    public string? CancelledByName { get; private set; }
    public string? Note { get; private set; }

    protected DayTicket() { }

    public static DayTicket Create(
        Guid soldBy,
        decimal priceAtPurchase,
        DateOnly ticketDate,
        Guid? memberId = null,
        string? guestName = null,
        string? guestPhone = null,
        string? ticketCode = null,
        string customerType = "GUEST",
        string ticketTypeCode = "DP-STD",
        string ticketTypeName = "Vé ngày tiêu chuẩn",
        int quantity = 1,
        bool isGrouped = false,
        decimal? unitPrice = null,
        bool applyVat = false,
        decimal vatPercent = 0m,
        decimal vatAmount = 0m,
        bool priceIncludesVat = false,
        string paymentMethod = "CASH",
        Guid? invoiceId = null,
        string? soldByName = null,
        string? note = null)
        => BuildTicket(
            status: TicketStatus.Active,
            soldBy: soldBy,
            priceAtPurchase: priceAtPurchase,
            ticketDate: ticketDate,
            memberId: memberId,
            guestName: guestName,
            guestPhone: guestPhone,
            ticketCode: ticketCode,
            customerType: customerType,
            ticketTypeCode: ticketTypeCode,
            ticketTypeName: ticketTypeName,
            quantity: quantity,
            isGrouped: isGrouped,
            unitPrice: unitPrice,
            applyVat: applyVat,
            vatPercent: vatPercent,
            vatAmount: vatAmount,
            priceIncludesVat: priceIncludesVat,
            paymentMethod: paymentMethod,
            invoiceId: invoiceId,
            soldByName: soldByName,
            note: note);

    public static DayTicket CreatePendingPayment(
        Guid soldBy,
        decimal priceAtPurchase,
        DateOnly ticketDate,
        Guid? memberId = null,
        string? guestName = null,
        string? guestPhone = null,
        string? ticketCode = null,
        string customerType = "GUEST",
        string ticketTypeCode = "DP-STD",
        string ticketTypeName = "Vé ngày tiêu chuẩn",
        int quantity = 1,
        bool isGrouped = false,
        decimal? unitPrice = null,
        bool applyVat = false,
        decimal vatPercent = 0m,
        decimal vatAmount = 0m,
        bool priceIncludesVat = false,
        string paymentMethod = "VIETQR",
        Guid? invoiceId = null,
        string? soldByName = null,
        string? note = null)
        => BuildTicket(
            status: TicketStatus.PendingPayment,
            soldBy: soldBy,
            priceAtPurchase: priceAtPurchase,
            ticketDate: ticketDate,
            memberId: memberId,
            guestName: guestName,
            guestPhone: guestPhone,
            ticketCode: ticketCode,
            customerType: customerType,
            ticketTypeCode: ticketTypeCode,
            ticketTypeName: ticketTypeName,
            quantity: quantity,
            isGrouped: isGrouped,
            unitPrice: unitPrice,
            applyVat: applyVat,
            vatPercent: vatPercent,
            vatAmount: vatAmount,
            priceIncludesVat: priceIncludesVat,
            paymentMethod: paymentMethod,
            invoiceId: invoiceId,
            soldByName: soldByName,
            note: note);

    private static DayTicket BuildTicket(
        string status,
        Guid soldBy,
        decimal priceAtPurchase,
        DateOnly ticketDate,
        Guid? memberId,
        string? guestName,
        string? guestPhone,
        string? ticketCode,
        string customerType,
        string ticketTypeCode,
        string ticketTypeName,
        int quantity,
        bool isGrouped,
        decimal? unitPrice,
        bool applyVat,
        decimal vatPercent,
        decimal vatAmount,
        bool priceIncludesVat,
        string paymentMethod,
        Guid? invoiceId,
        string? soldByName,
        string? note)
    {
        var id = Guid.NewGuid();
        return new DayTicket
        {
            Id = id,
            TicketCode = string.IsNullOrWhiteSpace(ticketCode)
                ? $"DT-{DateTime.UtcNow.AddHours(7):yyyyMMdd}-{id.ToString("N")[..6].ToUpperInvariant()}"
                : ticketCode.Trim(),
            CustomerType = string.Equals(customerType, "MEMBER", StringComparison.OrdinalIgnoreCase) ? "MEMBER" : "GUEST",
            MemberId = memberId,
            GuestName = string.IsNullOrWhiteSpace(guestName) ? null : guestName.Trim(),
            GuestPhone = string.IsNullOrWhiteSpace(guestPhone) ? null : guestPhone.Trim(),
            TicketTypeCode = string.IsNullOrWhiteSpace(ticketTypeCode) ? "DP-STD" : ticketTypeCode.Trim(),
            TicketTypeName = string.IsNullOrWhiteSpace(ticketTypeName) ? "Vé ngày tiêu chuẩn" : ticketTypeName.Trim(),
            Quantity = Math.Max(1, quantity),
            IsGrouped = isGrouped,
            UnitPrice = unitPrice ?? priceAtPurchase,
            ApplyVat = applyVat,
            VatPercent = applyVat ? vatPercent : 0m,
            VatAmount = applyVat ? vatAmount : 0m,
            PriceIncludesVat = applyVat && priceIncludesVat,
            PriceAtPurchase = priceAtPurchase,
            PaymentMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "CASH" : paymentMethod.Trim().ToUpperInvariant(),
            InvoiceId = invoiceId,
            SoldBy = soldBy,
            SoldByName = string.IsNullOrWhiteSpace(soldByName) ? null : soldByName.Trim(),
            TicketDate = ticketDate,
            Status = status,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim()
        };
    }

    public void AttachInvoice(Guid invoiceId)
    {
        InvoiceId = invoiceId;
    }

    public void UpdatePaymentMethod(string paymentMethod)
    {
        if (!string.IsNullOrWhiteSpace(paymentMethod))
        {
            PaymentMethod = paymentMethod.Trim().ToUpperInvariant();
        }
    }

    public void Activate()
    {
        Status = TicketStatus.Active;
    }

    public void MarkAsUsed()
    {
        Status = TicketStatus.Used;
        UsedAt = DateTime.UtcNow;
    }

    public void Cancel(string? reason = null, string? cancelledByName = null)
    {
        Status = TicketStatus.Cancelled;
        CancelledAt = DateTime.UtcNow;
        CancelReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        CancelledByName = string.IsNullOrWhiteSpace(cancelledByName) ? null : cancelledByName.Trim();
    }
}
