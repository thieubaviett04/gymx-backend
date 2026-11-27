using GymX.Domain.Common.Models;
using GymX.Domain.Constants;

namespace GymX.Domain.Entities.Finance;

public class Payment : EntityAuditBase
{
    public Guid InvoiceId { get; private set; }
    public string Method { get; private set; } = string.Empty;
    public decimal Amount { get; private set; }
    public string? GatewayTransactionRef { get; private set; }
    public string? Payload { get; private set; }
    public string Status { get; private set; } = PaymentTransactionStatus.Pending;
    public Guid? ReceivedBy { get; private set; }
    public DateTime? PaidAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }

    protected Payment() { }

    public static Payment Create(
        Guid invoiceId,
        string method,
        decimal amount,
        string? gatewayTransactionRef = null,
        Guid? receivedBy = null,
        string? payload = null,
        DateTime? expiresAt = null)
    {
        return new Payment
        {
            InvoiceId = invoiceId,
            Method = method,
            Amount = amount,
            GatewayTransactionRef = gatewayTransactionRef,
            Payload = payload,
            ReceivedBy = receivedBy,
            ExpiresAt = expiresAt,
            Status = PaymentTransactionStatus.Pending
        };
    }

    public static Payment CreateSuccess(Guid invoiceId, string method, decimal amount, DateTime paidAt, string? gatewayTransactionRef = null, Guid? receivedBy = null)
    {
        return new Payment
        {
            InvoiceId = invoiceId,
            Method = method,
            Amount = amount,
            GatewayTransactionRef = gatewayTransactionRef,
            ReceivedBy = receivedBy,
            Status = PaymentTransactionStatus.Success,
            PaidAt = paidAt
        };
    }

    public void MarkAsSuccess()
    {
        Status = PaymentTransactionStatus.Success;
        PaidAt = DateTime.UtcNow;
    }
    
    public void Fail()
    {
        Status = PaymentTransactionStatus.Failed;
    }

    public void Cancel()
    {
        Status = PaymentTransactionStatus.Cancelled;
    }
}
