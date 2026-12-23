using Microsoft.EntityFrameworkCore;
using VibeCast.Data;

namespace VibeCast.Episodes;

/// <summary>
/// The library page's episode-list filters (see <see cref="VibeCast.Components.Pages.Home"/>),
/// persisted in <see cref="VibeCast.AppHost.AppConfig.EpisodeFilters"/> so they survive a
/// restart. Each checked box *includes* its slice of episodes. Boxes in the same group
/// are OR'd and the groups are AND'd, so unchecking both boxes in a group empties the
/// list. Every episode falls in exactly one slice per group:
/// <list type="bullet">
/// <item>Status: <see cref="Unplayed"/> (not archived) / <see cref="Archived"/>.</item>
/// <item>Type: <see cref="Shorts"/> (YouTube, no enclosure, 5 min or less) / <see cref="Longs"/> (everything else, podcasts included).</item>
/// <item>Source: RSS <see cref="Downloaded"/> (file on disk) / RSS <see cref="NotDownloaded"/>,
/// YouTube <see cref="Streamed"/> (aired) / YouTube <see cref="Upcoming"/> (premiere not yet aired).</item>
/// </list>
/// <see cref="InProgressOnly"/> is the one restricting filter: when set, only unplayed
/// episodes with a saved resume position remain. The defaults reproduce the plain
/// active list.
/// </summary>
internal sealed class EpisodeFilters
{
    /// <summary>Max duration of a YouTube video still counted as a Short.</summary>
    public const int ShortMaxSeconds = 300;

    public bool Unplayed { get; set; } = true;

    public bool Archived { get; set; }

    public bool Shorts { get; set; } = true;

    public bool Longs { get; set; } = true;

    public bool Downloaded { get; set; } = true;

    public bool NotDownloaded { get; set; } = true;

    public bool Streamed { get; set; } = true;

    public bool Upcoming { get; set; } = true;

    public bool InProgressOnly { get; set; }

    /// <summary>How many filters differ from their defaults, shown on the Filters button.</summary>
    public int ChangedCount()
    {
        var defaults = new EpisodeFilters();
        return (Unplayed != defaults.Unplayed ? 1 : 0)
            + (Archived != defaults.Archived ? 1 : 0)
            + (Shorts != defaults.Shorts ? 1 : 0)
            + (Longs != defaults.Longs ? 1 : 0)
            + (Downloaded != defaults.Downloaded ? 1 : 0)
            + (NotDownloaded != defaults.NotDownloaded ? 1 : 0)
            + (Streamed != defaults.Streamed ? 1 : 0)
            + (Upcoming != defaults.Upcoming ? 1 : 0)
            + (InProgressOnly != defaults.InProgressOnly ? 1 : 0);
    }

    public void Reset()
    {
        var defaults = new EpisodeFilters();
        Unplayed = defaults.Unplayed;
        Archived = defaults.Archived;
        Shorts = defaults.Shorts;
        Longs = defaults.Longs;
        Downloaded = defaults.Downloaded;
        NotDownloaded = defaults.NotDownloaded;
        Streamed = defaults.Streamed;
        Upcoming = defaults.Upcoming;
        InProgressOnly = defaults.InProgressOnly;
    }

    /// <summary>Replaces every filter with one of the library's one-click views.</summary>
    public void ApplyPreset(EpisodeFilterPreset preset)
    {
        Reset();
        switch (preset)
        {
            case EpisodeFilterPreset.InProgress:
                InProgressOnly = true;
                break;
            case EpisodeFilterPreset.Downloaded:
                (NotDownloaded, Streamed, Upcoming) = (false, false, false);
                break;
            case EpisodeFilterPreset.Shorts:
                Longs = false;
                break;
        }
    }

    /// <summary>The one-click view the filters currently amount to, or null for a custom mix.</summary>
    public EpisodeFilterPreset? ActivePreset()
    {
        foreach (var preset in Enum.GetValues<EpisodeFilterPreset>())
        {
            var candidate = new EpisodeFilters();
            candidate.ApplyPreset(preset);
            if (candidate.Settings() == Settings())
            {
                return preset;
            }
        }

        return null;
    }

    private (bool, bool, bool, bool, bool, bool, bool, bool, bool) Settings() =>
        (Unplayed, Archived, Shorts, Longs, Downloaded, NotDownloaded, Streamed, Upcoming, InProgressOnly);

    /// <summary>
    /// Translates the filters (plus an optional case-insensitive title search) into SQL.
    /// The Downloaded/Not downloaded split here goes by the <see cref="Episode.IsDownloaded"/>
    /// flag; the flag can outlive its file (a deferred locked delete), so callers refine
    /// with <see cref="MatchesSource"/> once they've checked the disk.
    /// </summary>
    public IQueryable<Episode> Apply(IQueryable<Episode> query, string? titleSearch)
    {
        // Snapshot into locals: this instance is a shared config singleton another circuit
        // could flip mid-query.
        var (unplayed, archived) = (Unplayed, Archived);
        var (shorts, longs) = (Shorts, Longs);
        var (downloaded, notDownloaded, streamed, upcoming) = (Downloaded, NotDownloaded, Streamed, Upcoming);

        if (!unplayed || !archived)
        {
            query = query.Where(e => (unplayed && !e.IsArchived) || (archived && e.IsArchived));
        }

        if (!shorts || !longs)
        {
            query = query.Where(e =>
                (e.EnclosureUrl == null && e.DurationSeconds != null && e.DurationSeconds <= ShortMaxSeconds) ? shorts : longs);
        }

        if (!downloaded || !notDownloaded || !streamed || !upcoming)
        {
            // A flagged-downloaded row may still be "not downloaded" if its file is gone,
            // so Not downloaded lets every RSS row through and the disk check decides.
            query = query.Where(e => e.YouTubeVideoId == null
                ? notDownloaded || (downloaded && e.IsDownloaded)
                : e.ScheduledStartUtc == null ? streamed : upcoming);
        }

        if (InProgressOnly)
        {
            query = query.Where(e => !e.IsPlayed && e.PlaybackPositionSeconds > 0);
        }

        if (!string.IsNullOrWhiteSpace(titleSearch))
        {
            // SQLite LIKE is case-insensitive for ASCII; escape the user's own wildcards.
            var escaped = titleSearch.Trim().Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
            query = query.Where(e => EF.Functions.Like(e.Title, "%" + escaped + "%", @"\"));
        }

        return query;
    }

    /// <summary>
    /// Facet counts for the Filters menu: for each box, how many episodes of
    /// <paramref name="query"/> fall in its slice given the *other* groups' settings
    /// (its own group is opened up), so a count says what checking that box would show
    /// and the counts within a group add up. Downloaded/Not downloaded go by the
    /// <see cref="Episode.IsDownloaded"/> flag; the list's disk check can differ in the
    /// rare flagged-but-missing case.
    /// </summary>
    public async Task<EpisodeFilterCounts> CountAsync(IQueryable<Episode> query, string? titleSearch, CancellationToken cancellationToken)
    {
        var status = await With(f => (f.Unplayed, f.Archived) = (true, true)).Apply(query, titleSearch)
            .GroupBy(_ => 1)
            .Select(g => new { Unplayed = g.Count(e => !e.IsArchived), Archived = g.Count(e => e.IsArchived) })
            .FirstOrDefaultAsync(cancellationToken);

        var type = await With(f => (f.Shorts, f.Longs) = (true, true)).Apply(query, titleSearch)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Shorts = g.Count(e => e.EnclosureUrl == null && e.DurationSeconds != null && e.DurationSeconds <= ShortMaxSeconds),
                Longs = g.Count(e => !(e.EnclosureUrl == null && e.DurationSeconds != null && e.DurationSeconds <= ShortMaxSeconds)),
            })
            .FirstOrDefaultAsync(cancellationToken);

        var source = await With(f => (f.Downloaded, f.NotDownloaded, f.Streamed, f.Upcoming) = (true, true, true, true)).Apply(query, titleSearch)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Downloaded = g.Count(e => e.YouTubeVideoId == null && e.IsDownloaded),
                NotDownloaded = g.Count(e => e.YouTubeVideoId == null && !e.IsDownloaded),
                Streamed = g.Count(e => e.YouTubeVideoId != null && e.ScheduledStartUtc == null),
                Upcoming = g.Count(e => e.YouTubeVideoId != null && e.ScheduledStartUtc != null),
            })
            .FirstOrDefaultAsync(cancellationToken);

        var inProgress = await With(f => f.InProgressOnly = true).Apply(query, titleSearch).CountAsync(cancellationToken);

        return new EpisodeFilterCounts(
            status?.Unplayed ?? 0, status?.Archived ?? 0,
            type?.Shorts ?? 0, type?.Longs ?? 0,
            source?.Downloaded ?? 0, source?.NotDownloaded ?? 0, source?.Streamed ?? 0, source?.Upcoming ?? 0,
            inProgress);
    }

    // A copy with one group adjusted, so counting never mutates the shared config instance.
    private EpisodeFilters With(Action<EpisodeFilters> adjust)
    {
        var copy = (EpisodeFilters)MemberwiseClone();
        adjust(copy);
        return copy;
    }

    /// <summary>Final source check once the caller knows whether an RSS file is actually on disk.</summary>
    public bool MatchesSource(bool isYouTube, bool isUpcoming, bool isOnDisk) =>
        isYouTube
            ? (isUpcoming ? Upcoming : Streamed)
            : (isOnDisk ? Downloaded : NotDownloaded);
}

/// <summary>The library's one-click filter chips; each stands for a full set of <see cref="EpisodeFilters"/>.</summary>
internal enum EpisodeFilterPreset
{
    All,
    InProgress,
    Downloaded,
    Shorts,
}

/// <summary>Per-box episode counts shown in the Filters menu (see <see cref="EpisodeFilters.CountAsync"/>).</summary>
internal sealed record EpisodeFilterCounts(
    int Unplayed, int Archived,
    int Shorts, int Longs,
    int Downloaded, int NotDownloaded, int Streamed, int Upcoming,
    int InProgress);
