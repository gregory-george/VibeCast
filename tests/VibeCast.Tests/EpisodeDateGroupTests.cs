using System.Globalization;
using VibeCast.Episodes;
using Xunit;

namespace VibeCast.Tests;

public class EpisodeDateGroupTests
{
    // A Wednesday, late enough that a naive "24 hours ago" would miscount days.
    private static readonly DateTime Now = new(2026, 12, 23, 23, 30, 0);

    [Fact]
    public void RecentDays_GetTheirOwnHeading()
    {
        Assert.Equal(new("Today", true), EpisodeDateGroup.For(new(2026, 12, 23, 0, 5, 0), Now));
        Assert.Equal(new("Yesterday", true), EpisodeDateGroup.For(new(2026, 12, 22, 0, 5, 0), Now));
        Assert.Equal(new(Name("dddd", 17), true), EpisodeDateGroup.For(new(2026, 12, 17), Now));
    }

    [Fact]
    public void OlderEpisodes_AreGroupedByMonth()
    {
        Assert.Equal(new($"Earlier in {Name("MMMM", 16)}", false), EpisodeDateGroup.For(new(2026, 12, 16), Now));
        Assert.Equal(new(new DateTime(2026, 11, 3).ToString("MMMM", CultureInfo.CurrentCulture), false), EpisodeDateGroup.For(new(2026, 11, 3), Now));
        // Same month name, different year: must not merge with this year's.
        Assert.Equal(new(new DateTime(2025, 12, 23).ToString("MMMM yyyy", CultureInfo.CurrentCulture), false), EpisodeDateGroup.For(new(2025, 12, 23), Now));
    }

    [Fact]
    public void FutureDates_AreComingUp() =>
        Assert.Equal(new("Coming up", false), EpisodeDateGroup.For(new(2026, 12, 24), Now));

    private static string Name(string format, int decemberDay) =>
        new DateTime(2026, 12, decemberDay).ToString(format, CultureInfo.CurrentCulture);
}
