namespace JobFinder.Infrastructure;

// Dates shown to you are local; timestamps are stored in UTC.
public static class TimeProviderExtensions
{
    public static DateOnly LocalToday(this TimeProvider time) => DateOnly.FromDateTime(time.GetLocalNow().DateTime);

    public static DateTime ToLocal(this TimeProvider time, DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, time.LocalTimeZone);
}
