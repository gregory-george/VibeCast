using System.Globalization;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using VibeCast.AppHost;
using VibeCast.Data;
using VibeCast.Downloads;
using VibeCast.Episodes;
using VibeCast.Feeds;
using VibeCast.Playback;
using VibeCast.Retention;
using Xunit;

namespace VibeCast.Tests;

// Auto-download and keep-last-N must agree. An episode the cleanup would delete again is
// never auto-downloaded -- at launch, on refresh or on subscribe. Downloads the user asks
// for aren't limited.
public class KeepLastAutoDownloadTests
{
    [Fact]
    public async Task Sweep_DoesNotRedownloadWhatKeepLastRemoved()
    {
        using var factory = new TestDbContextFactory();
        await SeedAsync(factory, keepLast: 2, Downloaded(0), Downloaded(1), Downloaded(2), Downloaded(3));
        await new RetentionService(factory, new DownloadProgressTracker(), new AppConfig(), NullLogger<RetentionService>.Instance)
            .EnforceAllFeedsAsync(CancellationToken.None);
        Assert.Equal(2, (await factory.ReadEventLogAsync()).Count(e => e.Kind == EventKind.DownloadRemoved));

        Assert.Empty(await SweepAsync(factory));
    }

    [Fact]
    public async Task Sweep_ResumesInterruptedDownloadsInsideTheLimit()
    {
        using var factory = new TestDbContextFactory();
        var ids = await SeedAsync(factory, keepLast: 2, Missing(0), Downloaded(1), Missing(2));

        Assert.Equal([ids[0]], await SweepAsync(factory));
    }

    [Fact]
    public async Task Sweep_FillsFreeSlots_NewestFirst()
    {
        using var factory = new TestDbContextFactory();
        var ids = await SeedAsync(factory, keepLast: 3, Missing(5), Downloaded(1), Missing(3), Missing(4));

        Assert.Equal([ids[2], ids[3]], await SweepAsync(factory));
    }

    [Fact]
    public async Task Sweep_KeepLastZero_IsUnlimited()
    {
        using var factory = new TestDbContextFactory();
        var ids = await SeedAsync(factory, keepLast: 0, Missing(0), Missing(1), Missing(2));

        Assert.Equal(ids, await SweepAsync(factory));
    }

    [Fact]
    public async Task Sweep_NoPerFeedLimit_FollowsTheGlobalOne()
    {
        using var factory = new TestDbContextFactory();
        var ids = await SeedAsync(factory, keepLast: null, Missing(0), Missing(1), Missing(2));

        Assert.Equal([ids[0]], await SweepAsync(factory, new AppConfig { DefaultKeepLastCount = 1 }));
    }

    [Fact]
    public async Task Sweep_EpisodesThatWontDownload_DontUseUpTheLimit()
    {
        using var factory = new TestDbContextFactory();
        // Played: its file is on its way out. No enclosure: nothing to download.
        var ids = await SeedAsync(factory, keepLast: 1,
            Downloaded(0, e => e.IsPlayed = e.IsArchived = true),
            Missing(1, e => e.EnclosureUrl = null),
            Missing(2));

        Assert.Equal([ids[2]], await SweepAsync(factory));
    }

    [Fact]
    public async Task Sweep_SamePublishDate_KeepsTheOneOnDisk()
    {
        using var factory = new TestDbContextFactory();
        var published = DateTime.UtcNow.AddDays(-1);
        await SeedAsync(factory, keepLast: 1,
            Downloaded(1, e => e.PublishedAtUtc = published),
            Missing(1, e => e.PublishedAtUtc = published));

        // Swapping one for the other would repeat at every launch.
        Assert.Empty(await SweepAsync(factory));
    }

    [Fact]
    public async Task Refresh_QueuesOnlyNewEpisodesInsideTheLimit()
    {
        using var factory = new TestDbContextFactory();
        await SeedAsync(factory, keepLast: 2, Downloaded(3));
        var tracker = new DownloadProgressTracker();

        // Published 0, 1, 2 and 10 days ago; the stored episode sits between the last two.
        await BuildRefreshService(factory, tracker, Rss(0, 1, 2, 10)).RefreshAllAsync(CancellationToken.None);

        Assert.Equal(["Episode 0", "Episode 1"], QueuedTitles(tracker));
    }

    [Fact]
    public async Task Refresh_OldEpisodeAddedLate_IsNotQueuedWhenNewerFilesFillTheLimit()
    {
        using var factory = new TestDbContextFactory();
        await SeedAsync(factory, keepLast: 2, Downloaded(0), Downloaded(1));
        var tracker = new DownloadProgressTracker();

        await BuildRefreshService(factory, tracker, Rss(10)).RefreshAllAsync(CancellationToken.None);

        Assert.Empty(QueuedTitles(tracker));
    }

    [Fact]
    public async Task Subscribe_QueuesOnlyEpisodesInsideTheLimit()
    {
        using var factory = new TestDbContextFactory();
        var tracker = new DownloadProgressTracker();
        var client = ClientReturning(Rss(0, 1, 2, 3));
        var service = new FeedSubscriptionService(
            factory,
            new YouTubeChannelResolver(client),
            new FeedFetcher(client),
            new DownloadQueue(tracker),
            new DownloadCancellationRegistry(tracker),
            tracker,
            new FeedArtworkService(client, factory, new FeedRefreshNotifier(), NullLogger<FeedArtworkService>.Instance),
            new AppConfig { DefaultKeepLastCount = 2 });

        Assert.True((await service.AddFeedAsync("https://example.com/feed.xml", CancellationToken.None)).Success);

        Assert.Equal(["Episode 0", "Episode 1"], QueuedTitles(tracker));
    }

    [Fact]
    public async Task PressingPlay_DownloadsAnEpisodeOutsideTheLimit()
    {
        using var factory = new TestDbContextFactory();
        var ids = await SeedAsync(factory, keepLast: 1, Downloaded(0), Missing(1));
        var tracker = new DownloadProgressTracker();
        var queue = new DownloadQueue(tracker);
        var state = new EpisodeStateService(
            factory, queue, tracker, new DownloadCancellationRegistry(tracker), NullLogger<EpisodeStateService>.Instance);
        using var playback = new PlaybackService(factory, queue, tracker, state, new AppConfig());

        await playback.RequestPlayRssAsync(ids[1], CancellationToken.None);

        Assert.Equal(DownloadStatus.Queued, tracker.Get(ids[1])?.Status);
    }

    private static Episode Missing(int daysOld, Action<Episode>? change = null)
    {
        var episode = new Episode
        {
            DedupKey = $"seed:{Guid.NewGuid():N}",
            Title = $"Stored {daysOld}",
            PublishedAtUtc = DateTime.UtcNow.AddDays(-daysOld),
            EnclosureUrl = "https://cdn.example/stored.mp3",
            EnclosureMediaType = "audio/mpeg",
        };
        change?.Invoke(episode);
        return episode;
    }

    // Only the flags matter here; deleting a file that isn't there counts as deleted.
    private static Episode Downloaded(int daysOld, Action<Episode>? change = null) => Missing(daysOld, e =>
    {
        e.IsDownloaded = true;
        e.DownloadedFileName = $"{Guid.NewGuid():N}.mp3";
        change?.Invoke(e);
    });

    /// <summary>Stores one RSS feed with these episodes and returns their ids in the same order.</summary>
    private static async Task<int[]> SeedAsync(TestDbContextFactory factory, int? keepLast, params Episode[] episodes)
    {
        await using var db = factory.CreateDbContext();
        db.Feeds.Add(new Feed
        {
            OriginalUrl = "https://example/feed.xml",
            FeedUrl = "https://example/feed.xml",
            Slug = "keep-" + Guid.NewGuid().ToString("N"),
            Title = "Keep Feed",
            Type = FeedType.Rss,
            KeepLastCount = keepLast,
            DateAddedUtc = DateTime.UtcNow,
            Episodes = [.. episodes],
        });
        await db.SaveChangesAsync();
        return [.. episodes.Select(e => e.Id)];
    }

    /// <summary>Runs the launch sweep and returns the queued episode ids in queue order.</summary>
    private static async Task<List<int>> SweepAsync(TestDbContextFactory factory, AppConfig? config = null)
    {
        var tracker = new DownloadProgressTracker();
        var queue = new DownloadQueue(tracker);
        await new StartupDownloadSweep(factory, queue, config ?? new AppConfig()).RunAsync(CancellationToken.None);

        var queued = new List<int>();
        var count = tracker.GetAll().Count;
        if (count > 0)
        {
            await foreach (var request in queue.ReadAllAsync(CancellationToken.None))
            {
                queued.Add(request.EpisodeId);
                if (queued.Count == count)
                {
                    break;
                }
            }
        }

        return queued;
    }

    private static List<string> QueuedTitles(DownloadProgressTracker tracker) =>
        [.. tracker.GetAll().Select(s => s.EpisodeTitle).Order()];

    private static FeedRefreshService BuildRefreshService(TestDbContextFactory factory, DownloadProgressTracker tracker, string rss)
    {
        var client = ClientReturning(rss);
        var config = new AppConfig();
        return new FeedRefreshService(
            factory,
            new FeedFetcher(client),
            new DownloadQueue(tracker),
            new RetentionService(factory, tracker, config, NullLogger<RetentionService>.Instance),
            new FeedArtworkService(client, factory, new FeedRefreshNotifier(), NullLogger<FeedArtworkService>.Instance),
            new YouTubeChannelResolver(client),
            new YouTubeDurationService(client, factory, NullLogger<YouTubeDurationService>.Instance),
            new FeedRefreshNotifier(),
            config,
            NullLogger<FeedRefreshService>.Instance,
            retryDelayProvider: _ => TimeSpan.Zero);
    }

    private static HttpClient ClientReturning(string body) => new(new StubHttpMessageHandler(_ =>
        new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }));

    /// <summary>An RSS feed with one "Episode N" per entry, published N days ago.</summary>
    private static string Rss(params int[] daysOld)
    {
        var items = new StringBuilder();
        foreach (var days in daysOld)
        {
            var pubDate = DateTime.UtcNow.AddDays(-days).ToString("R", CultureInfo.InvariantCulture);
            items.Append($"""
                <item>
                  <guid>ep-{days}</guid>
                  <title>Episode {days}</title>
                  <pubDate>{pubDate}</pubDate>
                  <enclosure url="https://cdn.example/ep{days}.mp3" type="audio/mpeg" length="1" />
                </item>
                """);
        }

        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <rss version="2.0"><channel><title>Keep Feed</title>{items}</channel></rss>
            """;
    }
}
