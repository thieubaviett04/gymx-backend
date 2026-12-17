namespace GymX.Application.Common.Interfaces;

public interface IDateTimeProvider
{
    DateTime UtcNow { get; }
    DateOnly TodayVietnam => DateOnly.FromDateTime(UtcNow.AddHours(7));
    DateOnly ToVietnamDate(DateTime utcDateTime) => DateOnly.FromDateTime(utcDateTime.AddHours(7));
    DateTime ToVietnamDateTime(DateTime utcDateTime) => utcDateTime.AddHours(7);
}
