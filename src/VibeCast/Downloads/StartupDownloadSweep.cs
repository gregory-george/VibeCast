using Microsoft.EntityFrameworkCore;
using VibeCast.AppHost;
using VibeCast.Data;

namespace VibeCast.Downloads;

/// <summary>
/// Re-queues RSS enclosures that should be on disk but aren't -- i.e. auto-downloads
/// interrupted by a prior exit (their .partial file, if any, resumes via Range). Run once
/// per launch by HostRunner. Uses the same <see cref="AutoDownloadGate"/> as ingest as the
/// single source of truth for "should auto-download", so files that keep-last-N removed
/// stay removed. Enqueue only touches an in-memory channel, so this returns quickly; the
/// actual downloading happens on the worker.
/// </summary>
internal sealed class StartupDownloadSweep(
    IDbContextFactory<AppDbContext> dbContextFactory,
    DownloadQueue downloadQueue,
    AppConfig config)
{
    public async Task RunAsync(CancellationToken ct)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(ct);
        var feeds = await db.Feeds
            .AsNoTracking()
            .Where(f => f.AutoDownloadEnabled && !f.IsPaused)
            .Include(f => f.Episodes.Where(e => e.EnclosureUrl != null && !e.IsArchived && !e.IsPlayed))
            .ToListAsync(ct);

        foreach (var feed in feeds)
        {
            foreach (var episode in AutoDownloadGate.SelectForDownload(feed, feed.Episodes, config.KeepLastFor(feed)))
            {
                downloadQueue.Enqueue(episode.Id, episode.Title, feed.Title ?? feed.OriginalUrl);
            }
        }
    }
}
