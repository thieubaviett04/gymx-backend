using System.Text.Json;
using GymX.Application.Common.Helpers;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Application.Modules.POS.DTOs;
using GymX.Application.Modules.POS.Queries.GetPosCatalog;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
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
    IUnitOfWork unitOfWork,
    IEmployeeRepository? employeeRepository = null) : IRequestHandler<CheckoutPosCommand, Result<PosCheckoutResponse>>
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
        var vatPricing = VatPricing.Calculate(
            baseSubtotal,
            applyVat,
            effectiveVatPercent,
            request.PriceIncludesVat);
        var (preVatTotal, vatTotal, totalAmount) = (vatPricing.PreVatAmount, vatPricing.VatAmount, vatPricing.TotalWithVat);

        if (totalAmount < 0)
        {
            return Result.Failure<PosCheckoutResponse>(DayTicketErrors.InvalidAmount);
        }

        var effectiveStaffUserId = currentUserId.Value;
        string? staffName = null;
        if (request.SalesEmployeeId.HasValue)
        {
            if (employeeRepository is not null)
            {
                var performer = await employeeRepository.ResolvePerformerAsync(request.SalesEmployeeId.Value, cancellationToken);
                if (performer is null)
                {
                    return Result.Failure<PosCheckoutResponse>(EmployeeErrors.PerformerNotFound);
                }
                effectiveStaffUserId = performer.Value.UserId;
                staffName = performer.Value.FullName;
            }
            else
            {
                effectiveStaffUserId = request.SalesEmployeeId.Value;
            }
        }

        if (string.IsNullOrWhiteSpace(staffName))
        {
            var staff = await userRepository.GetByIdAsync(effectiveStaffUserId, cancellationToken);
            staffName = staff != null ? (!string.IsNullOrWhiteSpace(staff.FullName) ? staff.FullName : staff.Email) : null;
        }

        var isOnlineGateway = totalAmount > 0 && PaymentGatewayHelper.IsOnlineGateway(request.PaymentMethod);
        var paymentMethod = totalAmount <= 0
            ? PaymentMethodType.Cash
            : PaymentGatewayHelper.NormalizePaymentMethod(request.PaymentMethod);
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(vnToday, cancellationToken);

        var dayTicketsToCreate = new List<DayTicket>();
        var baseTicketCode = await dayTicketRepository.GenerateNextTicketCodeAsync(vnToday, cancellationToken);
        var nextTicketSequence = int.Parse(baseTicketCode.Split('-')[^1]);
        var ticketCodePrefix = $"DT-{vnToday:yyyyMMdd}-";

        string NextUniqueTicketCode()
        {
            var code = $"{ticketCodePrefix}{nextTicketSequence:D4}";
            nextTicketSequence++;
            return code;
        }

        if (request.IsGrouped)
        {
            var ticket = isOnlineGateway
                ? DayTicket.CreatePendingPayment(
                    soldBy: effectiveStaffUserId,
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
                    soldBy: effectiveStaffUserId,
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
                        soldBy: effectiveStaffUserId,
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
                        soldBy: effectiveStaffUserId,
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
                effectiveStaffUserId,
                invoiceDescription);

            var ticketIds = dayTicketsToCreate.Select(ticket => ticket.Id).ToList();
            var payloadJson = JsonSerializer.Serialize(new PosPaymentPayload(ticketIds));

            payment = Payment.Create(
                invoice.Id,
                paymentMethod,
                totalAmount,
                orderCode.ToString(),
                effectiveStaffUserId,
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
                effectiveStaffUserId,
                invoiceDescription);

            payment = Payment.CreateSuccess(
                invoice.Id,
                paymentMethod,
                totalAmount,
                nowUtc,
                $"PAY-{invoiceNumber}",
                effectiveStaffUserId);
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

        var dayTicketDtos = await dayTicketRepository.GetTicketDetailsByIdsAsync(
            dayTicketsToCreate.Select(t => t.Id),
            cancellationToken);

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
