using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class DayTicketRepository(ApplicationDbContext context) : GenericRepository<DayTicket>(context), IDayTicketRepository
{
    public async Task<List<DayTicketDto>> GetTodayTicketsAsync(DateOnly date, string? search, string? status, CancellationToken cancellationToken = default)
    {
        var query = context.DayTickets
            .AsNoTracking()
            .Where(t => t.TicketDate == date);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            query = query.Where(t => t.Status == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            query = query.Where(t =>
                (t.GuestName != null && t.GuestName.ToLower().Contains(s)) ||
                (t.GuestPhone != null && t.GuestPhone.Contains(s)));
        }

        var rawList = await (
            from t in query
            join u in context.Users on t.SoldBy equals u.Id into users
            from u in users.DefaultIfEmpty()
            join m in context.Members on t.MemberId equals m.Id into members
            from m in members.DefaultIfEmpty()
            join mu in context.Users on m.UserId equals mu.Id into memberUsers
            from mu in memberUsers.DefaultIfEmpty()
            orderby t.CreatedDate descending
            select new
            {
                t.Id,
                t.GuestName,
                t.GuestPhone,
                t.MemberId,
                MemberFullName = mu != null ? mu.FullName : null,
                MemberPhone = mu != null ? mu.PhoneNumber : null,
                t.TicketDate,
                t.PriceAtPurchase,
                t.Status,
                t.UsedAt,
                SoldByName = u != null ? (u.FullName != "" ? u.FullName : (u.Email ?? string.Empty)) : null,
                t.SoldBy
            }
        ).ToListAsync(cancellationToken);

        return rawList.Select(x => new DayTicketDto
        {
            Id = x.Id,
            TicketCode = $"DT-{x.Id.ToString()[..8].ToUpperInvariant()}",
            GuestName = x.GuestName ?? x.MemberFullName,
            GuestPhone = x.GuestPhone ?? x.MemberPhone,
            MemberId = x.MemberId,
            TicketDate = x.TicketDate,
            PriceAtPurchase = x.PriceAtPurchase,
            Status = x.Status,
            UsedAt = x.UsedAt,
            SoldByName = x.SoldByName,
            SoldBy = x.SoldBy
        }).ToList();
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
}
