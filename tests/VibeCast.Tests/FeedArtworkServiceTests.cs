using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging.Abstractions;
using VibeCast.AppHost;
using VibeCast.Data;
using VibeCast.Feeds;
using Xunit;

namespace VibeCast.Tests;

public class FeedArtworkServiceTests
{
    [Fact]
    public async Task EnsureArtworkAsync_NewCover_ClearsTheOldAccentAndNotifies_UnchangedCoverDoesNeither()
    {
        using var factory = new TestDbContextFactory();
        var slug = $"artwork-test-{Guid.NewGuid():N}";
        int feedId;
        await using (var db = factory.CreateDbContext())
        {
            var feed = new Feed
            {
                Type = FeedType.Rss,
                OriginalUrl = "https://example/feed",
                FeedUrl = "https://example/feed",
                Title = "Feed",
                Slug = slug,
                ArtworkUrl = "https://example/new.png",
                ArtworkDownloadedUrl = "https://example/old.png",
                AccentColor = "#ff8800",
            };
            db.Feeds.Add(feed);
            await db.SaveChangesAsync();
            feedId = feed.Id;
        }

        var notified = new List<int>();
        var notifier = new FeedRefreshNotifier();
        notifier.ArtworkChanged += notified.Add;
        using var client = new HttpClient(new StubHttpMessageHandler(_ =>
        {
            var content = new ByteArrayContent([1, 2, 3]);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        }));
        var service = new FeedArtworkService(client, factory, notifier, NullLogger<FeedArtworkService>.Instance);

        try
        {
            await service.EnsureArtworkAsync(feedId, CancellationToken.None);
            Assert.Equal([feedId], notified);
            await using (var db = factory.CreateDbContext())
            {
                var feed = (await db.Feeds.FindAsync(feedId))!;
                Assert.Null(feed.AccentColor);
                feed.AccentColor = "#00aaff";
                await db.SaveChangesAsync();
            }

            await service.EnsureArtworkAsync(feedId, CancellationToken.None);
            Assert.Equal([feedId], notified);
            await using (var db = factory.CreateDbContext())
            {
                Assert.Equal("#00aaff", (await db.Feeds.FindAsync(feedId))!.AccentColor);
            }
        }
        finally
        {
            var directory = Path.Combine(AppPaths.DownloadsDirectory, slug);
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
