using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class DayTicketRepository(ApplicationDbContext context) : GenericRepository<DayTicket>(context), IDayTicketRepository
{
    public async Task<PagedResult<DayTicketDto>> GetTicketsPagedAsync(
        DateOnly? date,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? search,
        string? status,
        string? customerType,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 200);

        var joined =
            from t in context.DayTickets.AsNoTracking()
            join u in context.Users.AsNoTracking() on t.SoldBy equals u.Id into users
            from u in users.DefaultIfEmpty()
            join m in context.Members.AsNoTracking() on t.MemberId equals m.Id into members
            from m in members.DefaultIfEmpty()
            join mu in context.Users.AsNoTracking() on m.UserId equals mu.Id into memberUsers
            from mu in memberUsers.DefaultIfEmpty()
            join inv in context.Invoices.AsNoTracking() on t.InvoiceId equals inv.Id into invoices
            from inv in invoices.DefaultIfEmpty()
            select new { t, u, m, mu, inv };

        if (date.HasValue)
        {
            joined = joined.Where(x => x.t.TicketDate == date.Value);
        }
        else
        {
            if (fromDate.HasValue)
            {
                joined = joined.Where(x => x.t.TicketDate >= fromDate.Value);
            }

            if (toDate.HasValue)
            {
                joined = joined.Where(x => x.t.TicketDate <= toDate.Value);
            }
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            joined = joined.Where(x => x.t.Status == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(customerType))
        {
            var normalizedCustomerType = customerType.Trim().ToUpperInvariant();
            joined = joined.Where(x => x.t.CustomerType == normalizedCustomerType);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            joined = joined.Where(x =>
                x.t.TicketCode.ToLower().Contains(s) ||
                x.t.TicketTypeName.ToLower().Contains(s) ||
                (x.t.GuestName != null && x.t.GuestName.ToLower().Contains(s)) ||
                (x.t.GuestPhone != null && x.t.GuestPhone.ToLower().Contains(s)) ||
                (x.m != null && x.m.MemberCode.ToLower().Contains(s)) ||
                (x.mu != null && x.mu.FullName != null && x.mu.FullName.ToLower().Contains(s)) ||
                (x.mu != null && x.mu.PhoneNumber != null && x.mu.PhoneNumber.ToLower().Contains(s)) ||
                (x.inv != null && x.inv.InvoiceNumber.ToLower().Contains(s)));
        }

        var totalCount = await joined.CountAsync(cancellationToken);
        var totalAmount = totalCount > 0
            ? await joined.SumAsync(x => x.t.PriceAtPurchase, cancellationToken)
            : 0m;

        var rows = await joined
            .OrderByDescending(x => x.t.CreatedDate)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .Select(x => new DayTicketDto
            {
                Id = x.t.Id,
                TicketCode = x.t.TicketCode,
                CustomerType = x.t.CustomerType,
                MemberId = x.t.MemberId,
                MemberCode = x.m != null ? x.m.MemberCode : null,
                CustomerName = x.t.GuestName ?? (x.mu != null ? x.mu.FullName : null),
                CustomerPhone = x.t.GuestPhone ?? (x.mu != null ? x.mu.PhoneNumber : null),
                CustomerEmail = x.mu != null ? x.mu.Email : null,
                GuestName = x.t.GuestName,
                GuestPhone = x.t.GuestPhone,
                TicketTypeCode = x.t.TicketTypeCode,
                TicketTypeName = x.t.TicketTypeName,
                Quantity = x.t.Quantity,
                IsGrouped = x.t.IsGrouped,
                UnitPrice = x.t.UnitPrice,
                ApplyVat = x.t.ApplyVat,
                VatPercent = x.t.VatPercent,
                VatAmount = x.t.VatAmount,
                PriceIncludesVat = x.t.PriceIncludesVat,
                PriceAtPurchase = x.t.PriceAtPurchase,
                PaymentMethod = x.t.PaymentMethod,
                InvoiceId = x.t.InvoiceId,
                InvoiceNumber = x.inv != null ? x.inv.InvoiceNumber : null,
                InvoiceStatus = x.inv != null ? x.inv.Status : null,
                TicketDate = x.t.TicketDate,
                Status = x.t.Status,
                UsedAt = x.t.UsedAt,
                SoldBy = x.t.SoldBy,
                SoldByName = !string.IsNullOrWhiteSpace(x.t.SoldByName)
                    ? x.t.SoldByName
                    : (x.u != null ? (!string.IsNullOrWhiteSpace(x.u.FullName) ? x.u.FullName : x.u.Email) : null),
                CreatedDate = x.t.CreatedDate,
                CancelledAt = x.t.CancelledAt,
                CancelReason = x.t.CancelReason,
                CancelledByName = x.t.CancelledByName,
                Note = x.t.Note
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<DayTicketDto>(rows, totalCount, safePage, safePageSize, totalAmount);
    }

    public async Task<DayTicketDto?> GetTicketDetailByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await (
            from t in context.DayTickets.AsNoTracking()
            where t.Id == id
            join u in context.Users.AsNoTracking() on t.SoldBy equals u.Id into users
            from u in users.DefaultIfEmpty()
            join m in context.Members.AsNoTracking() on t.MemberId equals m.Id into members
            from m in members.DefaultIfEmpty()
            join mu in context.Users.AsNoTracking() on m.UserId equals mu.Id into memberUsers
            from mu in memberUsers.DefaultIfEmpty()
            join inv in context.Invoices.AsNoTracking() on t.InvoiceId equals inv.Id into invoices
            from inv in invoices.DefaultIfEmpty()
            select new DayTicketDto
            {
                Id = t.Id,
                TicketCode = t.TicketCode,
                CustomerType = t.CustomerType,
                MemberId = t.MemberId,
                MemberCode = m != null ? m.MemberCode : null,
                CustomerName = t.GuestName ?? (mu != null ? mu.FullName : null),
                CustomerPhone = t.GuestPhone ?? (mu != null ? mu.PhoneNumber : null),
                CustomerEmail = mu != null ? mu.Email : null,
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
                InvoiceId = t.InvoiceId,
                InvoiceNumber = inv != null ? inv.InvoiceNumber : null,
                InvoiceStatus = inv != null ? inv.Status : null,
                TicketDate = t.TicketDate,
                Status = t.Status,
                UsedAt = t.UsedAt,
                SoldBy = t.SoldBy,
                SoldByName = !string.IsNullOrWhiteSpace(t.SoldByName)
                    ? t.SoldByName
                    : (u != null ? (!string.IsNullOrWhiteSpace(u.FullName) ? u.FullName : u.Email) : null),
                CreatedDate = t.CreatedDate,
                CancelledAt = t.CancelledAt,
                CancelReason = t.CancelReason,
                CancelledByName = t.CancelledByName,
                Note = t.Note
            }
        ).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<DayTicket>> GetByIdsAsync(IEnumerable<Guid> ticketIds, CancellationToken cancellationToken = default)
    {
        var ids = ticketIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await context.DayTickets
            .Where(ticket => ids.Contains(ticket.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<DayTicket>> GetByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        return await context.DayTickets
            .Where(ticket => ticket.InvoiceId == invoiceId)
            .OrderBy(ticket => ticket.CreatedDate)
            .ToListAsync(cancellationToken);
    }
}
