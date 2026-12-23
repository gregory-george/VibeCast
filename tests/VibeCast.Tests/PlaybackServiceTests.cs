using Microsoft.Extensions.Logging.Abstractions;
using VibeCast.AppHost;
using VibeCast.Data;
using VibeCast.Downloads;
using VibeCast.Episodes;
using VibeCast.Playback;
using Xunit;

namespace VibeCast.Tests;

// A finished episode opens at its end instead of starting over (CLAUDE.md, resume position).
public class PlaybackServiceTests
{
    [Theory]
    [InlineData(true, true, 0, true)]
    [InlineData(true, true, 120, false)] // seeked back after finishing: resume there
    [InlineData(true, false, 0, false)]
    [InlineData(false, true, 0, true)]
    [InlineData(false, true, 120, false)]
    [InlineData(false, false, 0, false)]
    public async Task Play_StartsAtEndOnlyWhenFinished(bool isRss, bool watched, int position, bool expected)
    {
        using var factory = new TestDbContextFactory();
        var tracker = new DownloadProgressTracker();
        var queue = new DownloadQueue(tracker);
        var state = new EpisodeStateService(
            factory, queue, tracker, new DownloadCancellationRegistry(tracker), NullLogger<EpisodeStateService>.Instance);
        using var playback = new PlaybackService(factory, queue, tracker, state, new AppConfig());

        var episode = new Episode
        {
            DedupKey = "test:1",
            Title = "Episode",
            PublishedAtUtc = DateTime.UtcNow,
            EnclosureUrl = isRss ? "https://cdn.example/ep.mp3" : null,
            EnclosureMediaType = isRss ? "audio/mpeg" : null,
            IsDownloaded = isRss,
            DownloadedFileName = isRss ? "ep.mp3" : null,
            YouTubeVideoId = isRss ? null : "v1",
            IsWatched = watched,
            PlaybackPositionSeconds = position,
            Feed = new Feed
            {
                OriginalUrl = "https://example/feed",
                FeedUrl = "https://example/feed",
                Slug = "playback",
                Type = isRss ? FeedType.Rss : FeedType.YouTube,
                DateAddedUtc = DateTime.UtcNow,
            },
        };
        await using (var db = factory.CreateDbContext())
        {
            db.Episodes.Add(episode);
            await db.SaveChangesAsync();
        }

        await (isRss
            ? playback.RequestPlayRssAsync(episode.Id, CancellationToken.None)
            : playback.PlayYouTubeAsync(episode.Id, CancellationToken.None));

        Assert.NotNull(playback.Current);
        Assert.Equal(expected, playback.Current.StartAtEnd);
        Assert.Equal(position, playback.Current.InitialPositionSeconds);
    }
}
