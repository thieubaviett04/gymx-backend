using System.Text.Json;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Common.Utilities;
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
    IEmployeeRepository? employeeRepository = null,
    IDateTimeProvider? dateTimeProvider = null) : IRequestHandler<CheckoutPosCommand, Result<PosCheckoutResponse>>
{
    public async Task<Result<PosCheckoutResponse>> Handle(CheckoutPosCommand request, CancellationToken cancellationToken)
    {
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        if (!currentUserId.HasValue || currentUserId.Value == Guid.Empty)
            return Result.Failure<PosCheckoutResponse>(Error.Unauthorized("Auth.Unauthorized", "Không xác định được nhân viên thực hiện thao tác."));

        var ticketCodeInput = !string.IsNullOrWhiteSpace(request.TicketTypeCode)
            ? request.TicketTypeCode.Trim()
            : request.Items?.FirstOrDefault()?.ItemCode;

        var catalogItem = GetPosCatalogQueryHandler.FindDayPassItem(ticketCodeInput);
        if (catalogItem is null)
            return Result.Failure<PosCheckoutResponse>(DayTicketErrors.InvalidTicketType);

        var quantity = request.Quantity > 0
            ? request.Quantity
            : (request.Items?.Sum(i => Math.Max(0, i.Quantity)) ?? 0);
        if (quantity < 1 || quantity > 100)
            return Result.Failure<PosCheckoutResponse>(DayTicketErrors.InvalidQuantity);

        var nowUtc = dateTimeProvider?.UtcNow ?? DateTime.UtcNow;
        var vnToday = dateTimeProvider?.TodayVietnam ?? DateOnly.FromDateTime(nowUtc.AddHours(7));
        var effectiveTicketDate = request.TicketDate ?? vnToday;
        if (effectiveTicketDate < vnToday)
            return Result.Failure<PosCheckoutResponse>(DayTicketErrors.InvalidTicketDate);

        var customerResult = await ResolveCustomerAsync(request, cancellationToken);
        if (!customerResult.IsSuccess)
            return Result.Failure<PosCheckoutResponse>(customerResult.Error);

        var (normalizedCustomerType, resolvedMemberId, customerName, customerPhone, customerEmail) = customerResult.Value;
        var (applyVat, effectiveVatPercent, vatPricing) = DayTicket.CalculateOrderPricing(
            catalogItem.Price, quantity, request.ApplyVat, request.VatPercent, request.PriceIncludesVat);
        if (vatPricing.TotalWithVat < 0)
            return Result.Failure<PosCheckoutResponse>(DayTicketErrors.InvalidAmount);

        var staffResult = await ResolveStaffAsync(request.SalesEmployeeId, currentUserId.Value, cancellationToken);
        if (!staffResult.IsSuccess)
            return Result.Failure<PosCheckoutResponse>(staffResult.Error);

        var (effectiveStaffUserId, staffName) = staffResult.Value;
        var totalAmount = vatPricing.TotalWithVat;
        var isOnlineGateway = totalAmount > 0 && PaymentMethodType.IsOnlineGateway(request.PaymentMethod);
        var paymentMethod = totalAmount <= 0 ? PaymentMethodType.Cash : PaymentMethodType.NormalizePaymentMethod(request.PaymentMethod);
        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(vnToday, cancellationToken);

        var dayTicketsToCreate = await BuildDayTicketsAsync(
            request, catalogItem, quantity, effectiveTicketDate, vnToday,
            normalizedCustomerType, resolvedMemberId, customerName, customerPhone,
            effectiveStaffUserId, staffName, applyVat, effectiveVatPercent,
            vatPricing.VatAmount, totalAmount, paymentMethod, isOnlineGateway, cancellationToken);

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
                new CreatePaymentRequest(orderCode, totalAmount, $"POS {invoiceNumber}", customerName, customerEmail, customerPhone),
                cancellationToken);
            if (!gatewayResult.IsSuccess)
                return Result.Failure<PosCheckoutResponse>(gatewayResult.Error);

            invoice = Invoice.Create(
                invoiceNumber, InvoiceReferenceType.DayTicket, referenceId, vatPricing.PreVatAmount,
                totalAmount, resolvedMemberId, customerName, customerPhone, effectiveStaffUserId, invoiceDescription);
            var payloadJson = JsonSerializer.Serialize(new PosPaymentPayload(dayTicketsToCreate.Select(t => t.Id).ToList()));
            payment = Payment.Create(invoice.Id, paymentMethod, totalAmount, orderCode.ToString(), effectiveStaffUserId, payloadJson, gatewayResult.Value.ExpiresAt);
            paymentInfo = PaymentGatewayInfoDto.FromGateway(gatewayResult.Value, invoice, totalAmount);
        }
        else
        {
            invoice = Invoice.CreatePaid(
                invoiceNumber, InvoiceReferenceType.DayTicket, referenceId, vatPricing.PreVatAmount,
                totalAmount, nowUtc, resolvedMemberId, customerName, customerPhone, effectiveStaffUserId, invoiceDescription);
            payment = Payment.CreateSuccess(invoice.Id, paymentMethod, totalAmount, nowUtc, $"PAY-{invoiceNumber}", effectiveStaffUserId);
        }

        foreach (var ticket in dayTicketsToCreate)
            ticket.AttachInvoice(invoice.Id);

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

        var dayTicketDtos = await dayTicketRepository.GetTicketDetailsByIdsAsync(dayTicketsToCreate.Select(t => t.Id), cancellationToken);
        return Result.Success(new PosCheckoutResponse
        {
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            InvoiceStatus = invoice.Status,
            Subtotal = vatPricing.PreVatAmount,
            VatAmount = vatPricing.VatAmount,
            TotalAmount = totalAmount,
            PaymentMethod = paymentMethod,
            IssuedAt = invoice.IssuedAt,
            CustomerName = customerName,
            CustomerPhone = customerPhone,
            DayTicketsCreated = dayTicketDtos,
            PaymentInfo = paymentInfo
        });
    }

    private async Task<Result<(string CustomerType, Guid? MemberId, string Name, string? Phone, string? Email)>> ResolveCustomerAsync(
        CheckoutPosCommand request,
        CancellationToken cancellationToken)
    {
        var normalizedType = string.Equals(request.CustomerType, "MEMBER", StringComparison.OrdinalIgnoreCase) ? "MEMBER" : "GUEST";
        if (normalizedType != "MEMBER")
        {
            var guestName = !string.IsNullOrWhiteSpace(request.GuestName) ? request.GuestName.Trim() : "Khách vãng lai";
            var guestPhone = string.IsNullOrWhiteSpace(request.GuestPhone) ? null : request.GuestPhone.Trim();
            return Result.Success<(string, Guid?, string, string?, string?)>((normalizedType, null, guestName, guestPhone, null));
        }

        if (!request.MemberId.HasValue || request.MemberId.Value == Guid.Empty)
            return Result.Failure<(string, Guid?, string, string?, string?)>(DayTicketErrors.MemberRequired);

        var member = await memberRepository.GetMemberDetailByIdAsync(request.MemberId.Value, cancellationToken);
        if (member is null)
            return Result.Failure<(string, Guid?, string, string?, string?)>(MemberErrors.NotFound);

        var name = !string.IsNullOrWhiteSpace(request.GuestName)
            ? request.GuestName.Trim()
            : (string.IsNullOrWhiteSpace(member.FullName) ? "Hội viên" : member.FullName);
        var phone = !string.IsNullOrWhiteSpace(request.GuestPhone) ? request.GuestPhone.Trim() : member.PhoneNumber;
        return Result.Success<(string, Guid?, string, string?, string?)>((normalizedType, member.Id, name, phone, member.Email));
    }

    private async Task<Result<(Guid StaffUserId, string? StaffName)>> ResolveStaffAsync(
        Guid? salesEmployeeId,
        Guid currentUserId,
        CancellationToken cancellationToken)
    {
        var effectiveStaffUserId = currentUserId;
        string? staffName = null;
        if (salesEmployeeId.HasValue)
        {
            if (employeeRepository is not null)
            {
                var performer = await employeeRepository.ResolvePerformerAsync(salesEmployeeId.Value, cancellationToken);
                if (performer is null)
                    return Result.Failure<(Guid, string?)>(EmployeeErrors.PerformerNotFound);

                effectiveStaffUserId = performer.Value.UserId;
                staffName = performer.Value.FullName;
            }
            else
            {
                effectiveStaffUserId = salesEmployeeId.Value;
            }
        }

        if (string.IsNullOrWhiteSpace(staffName))
        {
            var staff = await userRepository.GetByIdAsync(effectiveStaffUserId, cancellationToken);
            staffName = staff is not null ? (!string.IsNullOrWhiteSpace(staff.FullName) ? staff.FullName : staff.Email) : null;
        }

        return Result.Success((effectiveStaffUserId, staffName));
    }

    private async Task<List<DayTicket>> BuildDayTicketsAsync(
        CheckoutPosCommand request,
        PosCatalogItemDto catalogItem,
        int quantity,
        DateOnly effectiveTicketDate,
        DateOnly vnToday,
        string normalizedCustomerType,
        Guid? resolvedMemberId,
        string customerName,
        string? customerPhone,
        Guid effectiveStaffUserId,
        string? staffName,
        bool applyVat,
        decimal effectiveVatPercent,
        decimal vatTotal,
        decimal totalAmount,
        string paymentMethod,
        bool isOnlineGateway,
        CancellationToken cancellationToken)
    {
        var baseTicketCode = await dayTicketRepository.GenerateNextTicketCodeAsync(vnToday, cancellationToken);
        var nextTicketSequence = int.Parse(baseTicketCode.Split('-')[^1]);
        var ticketCodePrefix = $"DT-{vnToday:yyyyMMdd}-";

        return DayTicket.CreateOrderBatch(
            isOnlineGateway, request.IsGrouped, quantity, catalogItem.Price, totalAmount, vatTotal,
            applyVat, effectiveVatPercent, request.PriceIncludesVat, effectiveStaffUserId,
            effectiveTicketDate, resolvedMemberId, customerName, customerPhone,
            normalizedCustomerType, catalogItem.Code, catalogItem.Name, paymentMethod,
            staffName, request.Note, () => $"{ticketCodePrefix}{nextTicketSequence++:D4}");
    }
}
