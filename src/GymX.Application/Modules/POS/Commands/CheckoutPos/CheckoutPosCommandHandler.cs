using System.Text.Json;
using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.Helpers;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Application.Modules.POS.DTOs;
using GymX.Application.Modules.POS.Queries.GetPosCatalog;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.CheckoutPos;

public sealed class CheckoutPosCommandHandler(
    IInvoiceRepository invoiceRepository,
    IDayTicketRepository dayTicketRepository,
    IMemberRepository memberRepository,
    IUserRepository userRepository,
    IPaymentService paymentService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<CheckoutPosCommand, Result<PosCheckoutResponse>>
{
    public async Task<Result<PosCheckoutResponse>> Handle(CheckoutPosCommand request, CancellationToken cancellationToken)
    {
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        if (!currentUserId.HasValue || currentUserId.Value == Guid.Empty)
        {
            return Result.Failure<PosCheckoutResponse>(Error.Unauthorized("Auth.Unauthorized", "Không xác định được nhân viên thực hiện thao tác."));
        }

        // Resolve ticket type + quantity from flat fields first, falling back to legacy Items[0] if provided.
        var ticketCodeInput = !string.IsNullOrWhiteSpace(request.TicketTypeCode)
            ? request.TicketTypeCode.Trim()
            : request.Items?.FirstOrDefault()?.ItemCode;

        var catalogItem = GetPosCatalogQueryHandler.FindDayPassItem(ticketCodeInput);
        if (catalogItem == null)
        {
            return Result.Failure<PosCheckoutResponse>(Error.Validation("POS.InvalidTicketType", "Loại vé ngày không hợp lệ hoặc không còn hỗ trợ."));
        }

        var quantity = request.Quantity > 0
            ? request.Quantity
            : (request.Items?.Sum(i => Math.Max(0, i.Quantity)) ?? 0);

        if (quantity < 1 || quantity > 100)
        {
            return Result.Failure<PosCheckoutResponse>(Error.Validation("POS.InvalidQuantity", "Số lượng vé phải từ 1 đến 100."));
        }

        var nowUtc = DateTime.UtcNow;
        var vnToday = DateOnly.FromDateTime(nowUtc.AddHours(7));
        var effectiveTicketDate = request.TicketDate ?? vnToday;
        if (effectiveTicketDate < vnToday)
        {
            return Result.Failure<PosCheckoutResponse>(Error.Validation("POS.InvalidTicketDate", "Ngày hiệu lực vé ngày không được nhỏ hơn ngày hiện tại."));
        }

        var normalizedCustomerType = string.Equals(request.CustomerType, "MEMBER", StringComparison.OrdinalIgnoreCase)
            ? "MEMBER"
            : "GUEST";

        string customerName;
        string? customerPhone;
        string? customerEmail = null;
        string? memberCode = null;
        Guid? resolvedMemberId = null;

        if (normalizedCustomerType == "MEMBER")
        {
            if (!request.MemberId.HasValue || request.MemberId.Value == Guid.Empty)
            {
                return Result.Failure<PosCheckoutResponse>(Error.Validation("POS.MemberRequired", "Vui lòng chọn hội viên."));
            }

            var member = await memberRepository.GetMemberDetailByIdAsync(request.MemberId.Value, cancellationToken);
            if (member == null)
            {
                return Result.Failure<PosCheckoutResponse>(Error.NotFound("Member.NotFound", "Không tìm thấy hội viên đã chọn."));
            }

            resolvedMemberId = member.Id;
            memberCode = member.MemberCode;
            customerName = !string.IsNullOrWhiteSpace(request.GuestName)
                ? request.GuestName.Trim()
                : (string.IsNullOrWhiteSpace(member.FullName) ? "Hội viên" : member.FullName);
            customerPhone = !string.IsNullOrWhiteSpace(request.GuestPhone)
                ? request.GuestPhone.Trim()
                : member.PhoneNumber;
            customerEmail = member.Email;
        }
        else
        {
            customerName = !string.IsNullOrWhiteSpace(request.GuestName)
                ? request.GuestName.Trim()
                : "Khách vãng lai";
            customerPhone = string.IsNullOrWhiteSpace(request.GuestPhone) ? null : request.GuestPhone.Trim();
        }

        var baseSubtotal = catalogItem.Price * quantity;
        var applyVat = baseSubtotal > 0 && request.ApplyVat;
        var effectiveVatPercent = applyVat ? request.VatPercent : 0m;
        var (preVatTotal, vatTotal, totalAmount) = VatPricingHelper.Calculate(
            baseSubtotal,
            applyVat,
            effectiveVatPercent,
            request.PriceIncludesVat);

        if (totalAmount < 0)
        {
            return Result.Failure<PosCheckoutResponse>(Error.Validation("POS.InvalidAmount", "Tổng tiền thanh toán không hợp lệ."));
        }

        var staff = await userRepository.GetByIdAsync(currentUserId.Value, cancellationToken);
        var staffName = staff != null ? (!string.IsNullOrWhiteSpace(staff.FullName) ? staff.FullName : staff.Email) : null;

        var isOnlineGateway = totalAmount > 0 && PaymentGatewayHelper.IsOnlineGateway(request.PaymentMethod);
        var paymentMethod = totalAmount <= 0
            ? PaymentMethodType.Cash
            : PaymentGatewayHelper.NormalizePaymentMethod(request.PaymentMethod);
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(vnToday, cancellationToken);

        var dayTicketsToCreate = new List<DayTicket>();
        var generatedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string NextUniqueTicketCode()
        {
            string code;
            do
            {
                code = VatPricingHelper.GenerateTicketCode("DT");
            } while (!generatedCodes.Add(code));
            return code;
        }

        if (request.IsGrouped)
        {
            var ticket = isOnlineGateway
                ? DayTicket.CreatePendingPayment(
                    soldBy: currentUserId.Value,
                    priceAtPurchase: totalAmount,
                    ticketDate: effectiveTicketDate,
                    memberId: resolvedMemberId,
                    guestName: customerName,
                    guestPhone: customerPhone,
                    ticketCode: NextUniqueTicketCode(),
                    customerType: normalizedCustomerType,
                    ticketTypeCode: catalogItem.Code,
                    ticketTypeName: catalogItem.Name,
                    quantity: quantity,
                    isGrouped: true,
                    unitPrice: catalogItem.Price,
                    applyVat: applyVat,
                    vatPercent: effectiveVatPercent,
                    vatAmount: vatTotal,
                    priceIncludesVat: applyVat && request.PriceIncludesVat,
                    paymentMethod: paymentMethod,
                    soldByName: staffName,
                    note: request.Note)
                : DayTicket.Create(
                    soldBy: currentUserId.Value,
                    priceAtPurchase: totalAmount,
                    ticketDate: effectiveTicketDate,
                    memberId: resolvedMemberId,
                    guestName: customerName,
                    guestPhone: customerPhone,
                    ticketCode: NextUniqueTicketCode(),
                    customerType: normalizedCustomerType,
                    ticketTypeCode: catalogItem.Code,
                    ticketTypeName: catalogItem.Name,
                    quantity: quantity,
                    isGrouped: true,
                    unitPrice: catalogItem.Price,
                    applyVat: applyVat,
                    vatPercent: effectiveVatPercent,
                    vatAmount: vatTotal,
                    priceIncludesVat: applyVat && request.PriceIncludesVat,
                    paymentMethod: paymentMethod,
                    soldByName: staffName,
                    note: request.Note);

            dayTicketsToCreate.Add(ticket);
        }
        else
        {
            var perTicketPrice = Math.Floor(totalAmount / quantity);
            var priceRemainder = totalAmount - perTicketPrice * quantity;
            var perTicketVat = Math.Floor(vatTotal / quantity);
            var vatRemainder = vatTotal - perTicketVat * quantity;

            for (var index = 0; index < quantity; index++)
            {
                var lineTotal = perTicketPrice + (index == 0 ? priceRemainder : 0m);
                var lineVat = perTicketVat + (index == 0 ? vatRemainder : 0m);

                var ticket = isOnlineGateway
                    ? DayTicket.CreatePendingPayment(
                        soldBy: currentUserId.Value,
                        priceAtPurchase: lineTotal,
                        ticketDate: effectiveTicketDate,
                        memberId: resolvedMemberId,
                        guestName: customerName,
                        guestPhone: customerPhone,
                        ticketCode: NextUniqueTicketCode(),
                        customerType: normalizedCustomerType,
                        ticketTypeCode: catalogItem.Code,
                        ticketTypeName: catalogItem.Name,
                        quantity: 1,
                        isGrouped: false,
                        unitPrice: catalogItem.Price,
                        applyVat: applyVat,
                        vatPercent: effectiveVatPercent,
                        vatAmount: lineVat,
                        priceIncludesVat: applyVat && request.PriceIncludesVat,
                        paymentMethod: paymentMethod,
                        soldByName: staffName,
                        note: request.Note)
                    : DayTicket.Create(
                        soldBy: currentUserId.Value,
                        priceAtPurchase: lineTotal,
                        ticketDate: effectiveTicketDate,
                        memberId: resolvedMemberId,
                        guestName: customerName,
                        guestPhone: customerPhone,
                        ticketCode: NextUniqueTicketCode(),
                        customerType: normalizedCustomerType,
                        ticketTypeCode: catalogItem.Code,
                        ticketTypeName: catalogItem.Name,
                        quantity: 1,
                        isGrouped: false,
                        unitPrice: catalogItem.Price,
                        applyVat: applyVat,
                        vatPercent: effectiveVatPercent,
                        vatAmount: lineVat,
                        priceIncludesVat: applyVat && request.PriceIncludesVat,
                        paymentMethod: paymentMethod,
                        soldByName: staffName,
                        note: request.Note);

                dayTicketsToCreate.Add(ticket);
            }
        }

        var referenceId = dayTicketsToCreate.Count == 1 ? dayTicketsToCreate[0].Id : Guid.NewGuid();
        var groupLabel = request.IsGrouped ? " (gộp phiếu)" : string.Empty;
        var invoiceDescription = $"Thu tiền {catalogItem.Name} x{quantity}{groupLabel} - {effectiveTicketDate:dd/MM/yyyy}";

        PaymentGatewayInfoDto? paymentInfo = null;
        Invoice invoice;
        Payment payment;

        if (isOnlineGateway)
        {
            var orderCode = OrderCodeGenerator.NextOrderCode();
            var gatewayResult = await paymentService.CreatePaymentLinkAsync(
                new CreatePaymentRequest(
                    OrderCode: orderCode,
                    Amount: totalAmount,
                    Description: $"POS {invoiceNumber}",
                    BuyerName: customerName,
                    BuyerEmail: customerEmail,
                    BuyerPhone: customerPhone),
                cancellationToken);

            if (!gatewayResult.IsSuccess)
            {
                return Result.Failure<PosCheckoutResponse>(gatewayResult.Error);
            }

            invoice = Invoice.Create(
                invoiceNumber,
                InvoiceReferenceType.DayTicket,
                referenceId,
                preVatTotal,
                totalAmount,
                resolvedMemberId,
                customerName,
                customerPhone,
                currentUserId.Value,
                invoiceDescription);

            var ticketIds = dayTicketsToCreate.Select(ticket => ticket.Id).ToList();
            var payloadJson = JsonSerializer.Serialize(new PosPaymentPayload(ticketIds));

            payment = Payment.Create(
                invoice.Id,
                paymentMethod,
                totalAmount,
                orderCode.ToString(),
                currentUserId.Value,
                payloadJson,
                gatewayResult.Value.ExpiresAt);

            paymentInfo = PaymentGatewayHelper.ToInfoDto(gatewayResult.Value, invoice, totalAmount);
        }
        else
        {
            invoice = Invoice.CreatePaid(
                invoiceNumber,
                InvoiceReferenceType.DayTicket,
                referenceId,
                preVatTotal,
                totalAmount,
                nowUtc,
                resolvedMemberId,
                customerName,
                customerPhone,
                currentUserId.Value,
                invoiceDescription);

            payment = Payment.CreateSuccess(
                invoice.Id,
                paymentMethod,
                totalAmount,
                nowUtc,
                $"PAY-{invoiceNumber}",
                currentUserId.Value);
        }

        foreach (var ticket in dayTicketsToCreate)
        {
            ticket.AttachInvoice(invoice.Id);
        }

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await dayTicketRepository.AddRangeAsync(dayTicketsToCreate, cancellationToken);
            await invoiceRepository.AddAsync(invoice, cancellationToken);
            await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await notificationService.NotifyActivityAsync(
            isOnlineGateway ? "Tạo đơn vé ngày POS (chờ QR)" : "Thu tiền vé ngày POS",
            $"{(isOnlineGateway ? "đã tạo đơn vé ngày POS cho" : "đã thu tiền vé ngày POS của")} {customerName} ({catalogItem.Name} x{quantity} - {NotificationFormatter.Currency(totalAmount)} - {NotificationFormatter.PaymentMethod(paymentMethod)} - HĐ {invoice.InvoiceNumber}).",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        var dayTicketDtos = dayTicketsToCreate.Select(t => new DayTicketDto
        {
            Id = t.Id,
            TicketCode = t.TicketCode,
            CustomerType = t.CustomerType,
            MemberId = t.MemberId,
            MemberCode = memberCode,
            CustomerName = customerName,
            CustomerPhone = customerPhone,
            CustomerEmail = customerEmail,
            GuestName = t.GuestName,
            GuestPhone = t.GuestPhone,
            TicketTypeCode = t.TicketTypeCode,
            TicketTypeName = t.TicketTypeName,
            Quantity = t.Quantity,
            IsGrouped = t.IsGrouped,
            UnitPrice = t.UnitPrice,
            ApplyVat = t.ApplyVat,
            VatPercent = t.VatPercent,
            VatAmount = t.VatAmount,
            PriceIncludesVat = t.PriceIncludesVat,
            PriceAtPurchase = t.PriceAtPurchase,
            PaymentMethod = t.PaymentMethod,
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            InvoiceStatus = invoice.Status,
            TicketDate = t.TicketDate,
            Status = t.Status,
            UsedAt = t.UsedAt,
            SoldBy = t.SoldBy,
            SoldByName = staffName,
            CreatedDate = t.CreatedDate,
            Note = t.Note
        }).ToList();

        return Result.Success(new PosCheckoutResponse
        {
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            InvoiceStatus = invoice.Status,
            Subtotal = preVatTotal,
            VatAmount = vatTotal,
            TotalAmount = totalAmount,
            PaymentMethod = paymentMethod,
            IssuedAt = invoice.IssuedAt,
            CustomerName = customerName,
            CustomerPhone = customerPhone,
            DayTicketsCreated = dayTicketDtos,
            PaymentInfo = paymentInfo
        });
    }
}
