using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.Commands.HandleWebhook;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Payments.Queries.GetPaymentStatus;

public record GetPaymentStatusQuery(long OrderCode) : IRequest<Result<PaymentStatusDto>>;

public class GetPaymentStatusQueryHandler(
    IInvoiceRepository invoiceRepository,
    IPaymentService paymentService,
    ISender sender) : IRequestHandler<GetPaymentStatusQuery, Result<PaymentStatusDto>>
{
    public async Task<Result<PaymentStatusDto>> Handle(GetPaymentStatusQuery request, CancellationToken cancellationToken)
    {
        var orderCodeText = request.OrderCode.ToString();
        var payment = await invoiceRepository.GetPaymentByGatewayRefAsync(orderCodeText, cancellationToken);
        var invoice = payment is not null
            ? await invoiceRepository.GetByIdAsync(payment.InvoiceId, cancellationToken)
            : await invoiceRepository.GetByInvoiceNumberAsync(orderCodeText, cancellationToken);

        if (invoice is null)
        {
            return Result<PaymentStatusDto>.Failure(Error.NotFound("Invoice.NotFound", "Không tìm thấy hoá đơn thanh toán."));
        }

        payment ??= await invoiceRepository.GetPaymentByInvoiceIdAsync(invoice.Id, cancellationToken);

        var gatewayStatus = invoice.Status;
        if (payment?.Status == PaymentTransactionStatus.Cancelled && invoice.Status == InvoiceStatus.Pending)
        {
            gatewayStatus = "CANCELLED";
        }
        else if (invoice.Status == InvoiceStatus.Pending)
        {
            var gatewayResult = await paymentService.GetPaymentStatusAsync(request.OrderCode, cancellationToken);
            if (gatewayResult.IsSuccess)
            {
                gatewayStatus = gatewayResult.Value;
                if (string.Equals(gatewayStatus, "PAID", StringComparison.OrdinalIgnoreCase))
                {
                    await sender.Send(new HandlePaymentWebhookCommand(request.OrderCode, true), cancellationToken);
                    invoice = await invoiceRepository.GetByIdAsync(invoice.Id, cancellationToken) ?? invoice;
                    payment = await invoiceRepository.GetPaymentByInvoiceIdAsync(invoice.Id, cancellationToken);
                }
                else if (string.Equals(gatewayStatus, "CANCELLED", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(gatewayStatus, "EXPIRED", StringComparison.OrdinalIgnoreCase))
                {
                    await sender.Send(new HandlePaymentWebhookCommand(request.OrderCode, false), cancellationToken);
                    invoice = await invoiceRepository.GetByIdAsync(invoice.Id, cancellationToken) ?? invoice;
                    payment = await invoiceRepository.GetPaymentByInvoiceIdAsync(invoice.Id, cancellationToken);
                }
            }
        }

        return Result<PaymentStatusDto>.Success(new PaymentStatusDto
        {
            OrderCode = request.OrderCode,
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            InvoiceStatus = invoice.Status,
            PaymentStatus = payment?.Status ?? PaymentTransactionStatus.Pending,
            GatewayStatus = gatewayStatus,
            Amount = invoice.TotalAmount,
            ReferenceType = invoice.ReferenceType,
            ReferenceId = invoice.ReferenceId,
            CustomerName = invoice.CustomerName,
            PaidAt = invoice.PaidAt
        });
    }
}

