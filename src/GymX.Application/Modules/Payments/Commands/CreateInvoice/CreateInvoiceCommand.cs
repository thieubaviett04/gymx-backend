using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using MediatR;

namespace GymX.Application.Modules.Payments.Commands.CreateInvoice;

public record CreateInvoiceCommand(
    Guid? MemberId,
    decimal Amount,
    string Description,
    string? BuyerName = null,
    string? BuyerEmail = null,
    string? BuyerPhone = null) : IRequest<Result<CreatePaymentResponse>>;

public class CreateInvoiceCommandHandler(
    IInvoiceRepository invoiceRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateInvoiceCommand, Result<CreatePaymentResponse>>
{
    public async Task<Result<CreatePaymentResponse>> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0)
        {
            return Result<CreatePaymentResponse>.Failure(
                Error.Validation("Payment.InvalidAmount", "Số tiền thanh toán phải lớn hơn 0."));
        }

        var orderCode = OrderCodeGenerator.NextOrderCode();

        var paymentRequest = new CreatePaymentRequest(
            OrderCode: orderCode,
            Amount: request.Amount,
            Description: request.Description,
            BuyerName: request.BuyerName,
            BuyerEmail: request.BuyerEmail,
            BuyerPhone: request.BuyerPhone);

        var paymentResult = await paymentService.CreatePaymentLinkAsync(paymentRequest, cancellationToken);
        if (!paymentResult.IsSuccess)
        {
            return Result<CreatePaymentResponse>.Failure(paymentResult.Error);
        }

        var currentUserId = Guid.TryParse(currentUserService.UserId, out var userId) ? userId : (Guid?)null;
        var invoiceDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(invoiceDate, cancellationToken);

        var invoice = Invoice.Create(
            invoiceNumber: invoiceNumber,
            referenceType: InvoiceReferenceType.General,
            referenceId: Guid.NewGuid(),
            subtotal: request.Amount,
            totalAmount: request.Amount,
            memberId: request.MemberId,
            customerName: request.BuyerName,
            customerPhone: request.BuyerPhone,
            creatorId: currentUserId);

        var payment = Payment.Create(
            invoiceId: invoice.Id,
            method: PaymentMethodType.VietQr,
            amount: request.Amount,
            gatewayTransactionRef: orderCode.ToString(),
            receivedBy: currentUserId,
            expiresAt: paymentResult.Value.ExpiresAt);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await invoiceRepository.AddAsync(invoice, cancellationToken);
            await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Giao dịch thanh toán mới",
            $"đã tạo hóa đơn thanh toán {invoiceNumber} ({NotificationFormatter.Currency(request.Amount)}).",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result<CreatePaymentResponse>.Success(paymentResult.Value);
    }
}
