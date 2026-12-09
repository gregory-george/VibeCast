using VibeCast.EventLog;
using Xunit;

namespace VibeCast.Tests;

// The Event Log page's date ranges are whole local calendar days counting today, so
// "Last 3 days" is today plus the two days before, and "Yesterday" excludes today.
public class EventLogRangeTests
{
    // UTC-5 with no DST, so local midnight is always 05:00 UTC.
    private static readonly TimeZoneInfo Zone =
        TimeZoneInfo.CreateCustomTimeZone("Test-0500", TimeSpan.FromHours(-5), "Test-0500", "Test-0500");

    // 10:00 local on Dec 8.
    private static readonly DateTime UtcNow = new(2026, 12, 8, 15, 0, 0, DateTimeKind.Utc);

    private static DateTime LocalMidnightUtc(int month, int day) => new(2026, month, day, 5, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Today_StartsAtLocalMidnight_Unbounded()
    {
        Assert.Equal((LocalMidnightUtc(12, 8), (DateTime?)null), EventLogRanges.GetBounds(EventLogRange.Today, UtcNow, Zone));
    }

    [Fact]
    public void Yesterday_IsThatDayAlone()
    {
        Assert.Equal(
            (LocalMidnightUtc(12, 7), LocalMidnightUtc(12, 8)),
            EventLogRanges.GetBounds(EventLogRange.Yesterday, UtcNow, Zone));
    }

    [Fact]
    public void LastNDays_CountToday()
    {
        Assert.Equal(LocalMidnightUtc(12, 6), EventLogRanges.GetBounds(EventLogRange.Last3Days, UtcNow, Zone).FromUtc);
        Assert.Equal(LocalMidnightUtc(12, 2), EventLogRanges.GetBounds(EventLogRange.Last7Days, UtcNow, Zone).FromUtc);
        Assert.Equal(LocalMidnightUtc(11, 9), EventLogRanges.GetBounds(EventLogRange.Last30Days, UtcNow, Zone).FromUtc);
        Assert.Null(EventLogRanges.GetBounds(EventLogRange.Last30Days, UtcNow, Zone).ToUtc);
    }

    [Fact]
    public void AllTime_IsUnbounded()
    {
        Assert.Equal(((DateTime?)null, (DateTime?)null), EventLogRanges.GetBounds(EventLogRange.AllTime, UtcNow, Zone));
    }

    [Fact]
    public void Today_FollowsTheLocalDate_NotTheUtcDate()
    {
        // 03:00 UTC on Dec 8 is still 22:00 on Dec 7 locally.
        var lateEvening = new DateTime(2026, 12, 8, 3, 0, 0, DateTimeKind.Utc);

        Assert.Equal(LocalMidnightUtc(12, 7), EventLogRanges.GetBounds(EventLogRange.Today, lateEvening, Zone).FromUtc);
    }

    [Fact]
    public void Default_IsLastThreeDays()
    {
        Assert.Equal(EventLogRange.Last3Days, EventLogRanges.Default);
    }
}
