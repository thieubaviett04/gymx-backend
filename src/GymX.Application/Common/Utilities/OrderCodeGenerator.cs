namespace GymX.Application.Common.Utilities;

public static class OrderCodeGenerator
{
    private static long lastOrderCode;

    public static long NextOrderCode()
    {
        var candidate = long.Parse(DateTimeOffset.UtcNow.ToString("yyMMddHHmmssfff"));
        while (true)
        {
            var previous = Volatile.Read(ref lastOrderCode);
            var next = candidate > previous ? candidate : previous + 1;
            if (Interlocked.CompareExchange(ref lastOrderCode, next, previous) == previous)
                return next;
        }
    }
}
