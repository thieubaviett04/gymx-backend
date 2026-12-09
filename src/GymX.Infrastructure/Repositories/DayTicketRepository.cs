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
            from t in Context.DayTickets.AsNoTracking()
            join u in Context.Users.AsNoTracking() on t.SoldBy equals u.Id into users
            from u in users.DefaultIfEmpty()
            join m in Context.Members.AsNoTracking() on t.MemberId equals m.Id into members
            from m in members.DefaultIfEmpty()
            join mu in Context.Users.AsNoTracking() on m.UserId equals mu.Id into memberUsers
            from mu in memberUsers.DefaultIfEmpty()
            join inv in Context.Invoices.AsNoTracking() on t.InvoiceId equals inv.Id into invoices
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
            var pattern = $"%{search.Trim()}%";
            joined = joined.Where(x =>
                EF.Functions.ILike(x.t.TicketCode, pattern) ||
                EF.Functions.ILike(x.t.TicketTypeName, pattern) ||
                (x.t.GuestName != null && EF.Functions.ILike(x.t.GuestName, pattern)) ||
                (x.t.GuestPhone != null && EF.Functions.ILike(x.t.GuestPhone, pattern)) ||
                (x.m != null && EF.Functions.ILike(x.m.MemberCode, pattern)) ||
                (x.mu != null && x.mu.FullName != null && EF.Functions.ILike(x.mu.FullName, pattern)) ||
                (x.mu != null && x.mu.PhoneNumber != null && EF.Functions.ILike(x.mu.PhoneNumber, pattern)) ||
                (x.inv != null && EF.Functions.ILike(x.inv.InvoiceNumber, pattern)));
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
        var items = await GetTicketDetailsByIdsAsync([id], cancellationToken);
        return items.FirstOrDefault();
    }

    public async Task<List<DayTicketDto>> GetTicketDetailsByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count == 0)
        {
            return [];
        }

        return await (
            from t in Context.DayTickets.AsNoTracking()
            where idList.Contains(t.Id)
            join u in Context.Users.AsNoTracking() on t.SoldBy equals u.Id into users
            from u in users.DefaultIfEmpty()
            join m in Context.Members.AsNoTracking() on t.MemberId equals m.Id into members
            from m in members.DefaultIfEmpty()
            join mu in Context.Users.AsNoTracking() on m.UserId equals mu.Id into memberUsers
            from mu in memberUsers.DefaultIfEmpty()
            join inv in Context.Invoices.AsNoTracking() on t.InvoiceId equals inv.Id into invoices
            from inv in invoices.DefaultIfEmpty()
            orderby t.CreatedDate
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
        ).ToListAsync(cancellationToken);
    }

    public async Task<List<DayTicket>> GetByIdsAsync(IEnumerable<Guid> ticketIds, CancellationToken cancellationToken = default)
    {
        var ids = ticketIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await Context.DayTickets
            .Where(ticket => ids.Contains(ticket.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<DayTicket>> GetByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        return await Context.DayTickets
            .Where(ticket => ticket.InvoiceId == invoiceId)
            .OrderBy(ticket => ticket.CreatedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<string> GenerateNextTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        var prefix = $"DT-{date:yyyyMMdd}-";
        var existingCodes = await Context.DayTickets
            .AsNoTracking()
            .Where(ticket => ticket.TicketCode.StartsWith(prefix))
            .Select(ticket => ticket.TicketCode)
            .ToListAsync(cancellationToken);

        var maxSeq = 0;
        foreach (var code in existingCodes)
        {
            if (code.Length <= prefix.Length) continue;
            var suffix = code[prefix.Length..];
            if (int.TryParse(suffix, out var seq) && seq > maxSeq)
            {
                maxSeq = seq;
            }
        }

        return $"{prefix}{(maxSeq + 1):D4}";
    }
}
