using VibeCast.AppHost;
using VibeCast.Data;

namespace VibeCast.Downloads;

/// <summary>
/// Decides what is downloaded without the user asking, both at ingest and by the startup
/// sweep. Downloads the user starts (Download, Play, Unarchive) don't come through here.
/// </summary>
internal static class AutoDownloadGate
{
    /// <summary>
    /// Picks which of one feed's episodes to queue now, newest first: those that pass
    /// <see cref="ShouldAutoDownload"/>, aren't on disk, and would survive keep-last-N once
    /// they land. Without that last check the cleanup deletes the extra files and the next
    /// launch downloads them all again.
    /// </summary>
    /// <param name="episodes">
    /// All the feed's unplayed episodes, downloaded ones included: they take up the limit.
    /// </param>
    /// <param name="keepLast">The feed's limit (<see cref="AppConfig.KeepLastFor"/>); 0 means none.</param>
    public static IReadOnlyList<Episode> SelectForDownload(Feed feed, IEnumerable<Episode> episodes, int keepLast)
    {
        // Newest first is RetentionService's order. On equal dates the file already on disk
        // wins, so two episodes can't keep replacing each other.
        var wanted = episodes
            .Where(e => !e.IsPlayed && (e.IsDownloaded || ShouldAutoDownload(feed, e)))
            .OrderByDescending(e => e.PublishedAtUtc)
            .ThenByDescending(e => e.IsDownloaded)
            .ThenByDescending(e => e.Id)
            .AsEnumerable();

        if (keepLast > 0)
        {
            wanted = wanted.Take(keepLast);
        }

        return [.. wanted.Where(e => !e.IsDownloaded)];
    }

    /// <summary>
    /// The rules for a single episode: RSS enclosures only (YouTube never downloads), the
    /// per-feed pause flag, the per-feed auto-download toggle, and the per-feed max-age
    /// cutoff (null = no limit). An episode that ages past the cutoff while still
    /// undownloaded simply never auto-downloads; it is not retroactively purged. Also skips
    /// episodes already marked played/archived (e.g. the back-catalog FeedSubscriptionService
    /// archives on initial subscribe), so they aren't immediately re-queued.
    /// </summary>
    public static bool ShouldAutoDownload(Feed feed, Episode episode)
    {
        if (episode.EnclosureUrl is null)
        {
            return false;
        }

        if (episode.IsPlayed || episode.IsArchived)
        {
            return false;
        }

        if (feed.IsPaused)
        {
            return false;
        }

        if (!feed.AutoDownloadEnabled)
        {
            return false;
        }

        if (feed.AutoDownloadMaxAgeDays is { } maxAgeDays)
        {
            var cutoff = DateTime.UtcNow.AddDays(-maxAgeDays);
            if (episode.PublishedAtUtc < cutoff)
            {
                return false;
            }
        }

        return true;
    }
}
