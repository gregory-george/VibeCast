using System.Globalization;

namespace VibeCast.Episodes;

/// <summary>
/// The date heading an episode sits under in the library list: single days for the past
/// week, then whole months, so a long back catalog doesn't turn into a heading per episode.
/// </summary>
/// <param name="Label">The heading text.</param>
/// <param name="IsSingleDay">False for a month heading, where each row still needs its own date.</param>
internal sealed record EpisodeDateGroup(string Label, bool IsSingleDay)
{
    public static EpisodeDateGroup For(DateTime publishedLocal, DateTime todayLocal)
    {
        var (date, today) = (publishedLocal.Date, todayLocal.Date);
        var daysAgo = (today - date).Days;

        return daysAgo switch
        {
            < 0 => new("Coming up", IsSingleDay: false),
            0 => new("Today", IsSingleDay: true),
            1 => new("Yesterday", IsSingleDay: true),
            < 7 => new(date.ToString("dddd", CultureInfo.CurrentCulture), IsSingleDay: true),
            _ when date.Year == today.Year && date.Month == today.Month =>
                new($"Earlier in {date.ToString("MMMM", CultureInfo.CurrentCulture)}", IsSingleDay: false),
            _ when date.Year == today.Year => new(date.ToString("MMMM", CultureInfo.CurrentCulture), IsSingleDay: false),
            _ => new(date.ToString("MMMM yyyy", CultureInfo.CurrentCulture), IsSingleDay: false),
        };
    }
}
