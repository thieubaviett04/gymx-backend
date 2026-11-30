using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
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
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork) : IRequestHandler<CheckoutPosCommand, Result<PosCheckoutResponse>>
{
    public async Task<Result<PosCheckoutResponse>> Handle(CheckoutPosCommand request, CancellationToken cancellationToken)
    {
        var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : (Guid?)null;
        if (!currentUserId.HasValue || currentUserId.Value == Guid.Empty)
        {
            return Result.Failure<PosCheckoutResponse>(Error.Unauthorized("Auth.Unauthorized", "Không xác định được nhân viên thực hiện thao tác."));
        }

        if (request.Items == null || request.Items.Count == 0)
        {
            return Result.Failure<PosCheckoutResponse>(Error.Validation("POS.EmptyItems", "Danh sách sản phẩm không được để trống."));
        }

        var totalAmount = request.Items.Sum(x => x.Quantity * x.UnitPrice);
        if (totalAmount <= 0)
        {
            return Result.Failure<PosCheckoutResponse>(Error.Validation("POS.InvalidAmount", "Tổng tiền thanh toán phải lớn hơn 0."));
        }

        var staff = await userRepository.GetByIdAsync(currentUserId.Value, cancellationToken);
        var staffName = staff != null ? (string.IsNullOrWhiteSpace(staff.FullName) ? staff.Email : staff.FullName) : null;

        string customerName;
        string? customerPhone;

        if (string.Equals(request.CustomerType, "MEMBER", StringComparison.OrdinalIgnoreCase) && request.MemberId.HasValue)
        {
            var member = await memberRepository.GetMemberDetailByIdAsync(request.MemberId.Value, cancellationToken);
            customerName = !string.IsNullOrWhiteSpace(request.GuestName)
                ? request.GuestName.Trim()
                : (member?.FullName ?? "Hội viên");
            customerPhone = !string.IsNullOrWhiteSpace(request.GuestPhone)
                ? request.GuestPhone.Trim()
                : member?.PhoneNumber;
        }
        else
        {
            customerName = !string.IsNullOrWhiteSpace(request.GuestName)
                ? request.GuestName.Trim()
                : "Khách vãng lai";
            customerPhone = request.GuestPhone?.Trim();
        }

        var nowUtc = DateTime.UtcNow;
        var invoiceDate = DateOnly.FromDateTime(nowUtc.AddHours(7));

        var dayTicketsToCreate = new List<DayTicket>();
        foreach (var item in request.Items.Where(x => string.Equals(x.Category, "DAY_PASS", StringComparison.OrdinalIgnoreCase)))
        {
            for (var i = 0; i < item.Quantity; i++)
            {
                var ticket = DayTicket.Create(
                    soldBy: currentUserId.Value,
                    priceAtPurchase: item.UnitPrice,
                    ticketDate: invoiceDate,
                    memberId: request.MemberId,
                    guestName: customerName,
                    guestPhone: customerPhone);
                dayTicketsToCreate.Add(ticket);
            }
        }

        var isAllDayPass = request.Items.All(x => string.Equals(x.Category, "DAY_PASS", StringComparison.OrdinalIgnoreCase));
        var referenceType = isAllDayPass ? InvoiceReferenceType.DayTicket : InvoiceReferenceType.PosRetail;
        var referenceId = dayTicketsToCreate.Count == 1 ? dayTicketsToCreate[0].Id : Guid.NewGuid();

        var invoiceNumber = await invoiceRepository.GenerateNextInvoiceNumberAsync(invoiceDate, cancellationToken);

        var invoice = Invoice.CreatePaid(
            invoiceNumber,
            referenceType,
            referenceId,
            totalAmount,
            totalAmount,
            nowUtc,
            request.MemberId,
            customerName,
            customerPhone,
            currentUserId.Value);

        var paymentMethod = string.Equals(request.PaymentMethod, "BANK_TRANSFER", StringComparison.OrdinalIgnoreCase)
            ? PaymentMethodType.BankTransfer
            : (string.Equals(request.PaymentMethod, "ONLINE_GATEWAY", StringComparison.OrdinalIgnoreCase)
                ? PaymentMethodType.OnlineGateway
                : PaymentMethodType.Cash);

        var payment = Payment.CreateSuccess(
            invoice.Id,
            paymentMethod,
            totalAmount,
            nowUtc,
            $"PAY-{invoiceNumber}",
            currentUserId.Value);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            if (dayTicketsToCreate.Count > 0)
            {
                await dayTicketRepository.AddRangeAsync(dayTicketsToCreate, cancellationToken);
            }
            await invoiceRepository.AddAsync(invoice, cancellationToken);
            await invoiceRepository.AddPaymentAsync(payment, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var dayTicketDtos = dayTicketsToCreate.Select(t => new DayTicketDto
        {
            Id = t.Id,
            TicketCode = $"DT-{t.Id.ToString()[..8].ToUpperInvariant()}",
            GuestName = t.GuestName,
            GuestPhone = t.GuestPhone,
            MemberId = t.MemberId,
            TicketDate = t.TicketDate,
            PriceAtPurchase = t.PriceAtPurchase,
            Status = t.Status,
            UsedAt = t.UsedAt,
            SoldByName = staffName,
            SoldBy = t.SoldBy
        }).ToList();

        return Result.Success(new PosCheckoutResponse
        {
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            TotalAmount = totalAmount,
            PaymentMethod = paymentMethod,
            IssuedAt = invoice.IssuedAt,
            CustomerName = customerName,
            CustomerPhone = customerPhone,
            DayTicketsCreated = dayTicketDtos
        });
    }
}
