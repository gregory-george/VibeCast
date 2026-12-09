namespace VibeCast.EventLog;

/// <summary>The Event Log page's date-range choices. Not persisted: each visit opens on <see cref="EventLogRanges.Default"/>.</summary>
internal enum EventLogRange
{
    Today,
    Yesterday,
    Last3Days,
    Last7Days,
    Last30Days,
    AllTime,
}

internal static class EventLogRanges
{
    public const EventLogRange Default = EventLogRange.Last3Days;

    public static string Label(EventLogRange range) => range switch
    {
        EventLogRange.Today => "Today",
        EventLogRange.Yesterday => "Yesterday",
        EventLogRange.Last3Days => "Last 3 days",
        EventLogRange.Last7Days => "Last 7 days",
        EventLogRange.Last30Days => "Last 30 days",
        EventLogRange.AllTime => "All time",
        _ => range.ToString(),
    };

    /// <summary>
    /// The range as UTC bounds: <c>FromUtc</c> inclusive, <c>ToUtc</c> exclusive, null for
    /// unbounded. Ranges are whole calendar days in <paramref name="zone"/> (the server's
    /// local zone in the app -- the browser is on the same machine), counting today: "Last
    /// 3 days" is today plus the two days before it, and "Yesterday" is that day alone.
    /// </summary>
    public static (DateTime? FromUtc, DateTime? ToUtc) GetBounds(EventLogRange range, DateTime utcNow, TimeZoneInfo zone)
    {
        var today = DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(utcNow, zone).Date, DateTimeKind.Unspecified);

        return range switch
        {
            EventLogRange.Today => (StartOfDayUtc(today, zone), null),
            EventLogRange.Yesterday => (StartOfDayUtc(today.AddDays(-1), zone), StartOfDayUtc(today, zone)),
            EventLogRange.Last3Days => (StartOfDayUtc(today.AddDays(-2), zone), null),
            EventLogRange.Last7Days => (StartOfDayUtc(today.AddDays(-6), zone), null),
            EventLogRange.Last30Days => (StartOfDayUtc(today.AddDays(-29), zone), null),
            _ => (null, null),
        };
    }

    // Local midnight as UTC. In zones whose DST change skips midnight itself, the day
    // starts at the first local time that exists.
    private static DateTime StartOfDayUtc(DateTime localDate, TimeZoneInfo zone)
    {
        var start = localDate;
        while (zone.IsInvalidTime(start))
        {
            start = start.AddMinutes(15);
        }

        return TimeZoneInfo.ConvertTimeToUtc(start, zone);
    }
}
