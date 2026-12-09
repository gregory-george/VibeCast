using Microsoft.EntityFrameworkCore;
using VibeCast.Data;
using VibeCast.EventLog;
using Xunit;

namespace VibeCast.Tests;

// The notifier tells open Event Log pages about new entries: only after a save that
// inserted entries has committed -- never for saves without entries, nor failed ones.
public class EventLogNotifierTests
{
    [Fact]
    public async Task RaisesAfterASaveThatAddsEntries()
    {
        var notifier = new EventLogNotifier();
        using var factory = new TestDbContextFactory(notifier);
        var raised = 0;
        notifier.Recorded += () => raised++;

        await using var db = factory.CreateDbContext();
        var feed = NewFeed();
        db.Feeds.Add(feed);
        await db.SaveChangesAsync();
        Assert.Equal(0, raised); // no entries in that save

        db.EventLog.Add(EventLogEntry.ForFeed(EventKind.FeedPaused, feed));
        db.EventLog.Add(EventLogEntry.ForFeed(EventKind.FeedResumed, feed));
        await db.SaveChangesAsync();
        Assert.Equal(1, raised); // once per save, not per entry

        feed.IsPaused = true;
        await db.SaveChangesAsync();
        Assert.Equal(1, raised); // the saved entries aren't "added" again
    }

    [Fact]
    public async Task DoesNotRaiseForAFailedSave_NorForTheContextsNextSave()
    {
        var notifier = new EventLogNotifier();
        using var factory = new TestDbContextFactory(notifier);
        var raised = 0;
        notifier.Recorded += () => raised++;

        await using (var seed = factory.CreateDbContext())
        {
            seed.Feeds.Add(NewFeed(slug: "taken"));
            await seed.SaveChangesAsync();
        }

        await using var db = factory.CreateDbContext();
        var duplicate = NewFeed(slug: "taken");
        db.Feeds.Add(duplicate);
        db.EventLog.Add(EventLogEntry.ForFeed(EventKind.FeedAdded, duplicate));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(0, raised);

        // The failed save mustn't leave the context flagged for a later, entry-free save.
        db.ChangeTracker.Clear();
        db.Feeds.Add(NewFeed(slug: "free"));
        await db.SaveChangesAsync();
        Assert.Equal(0, raised);
    }

    private static Feed NewFeed(string? slug = null)
    {
        slug ??= "notify-" + Guid.NewGuid().ToString("N");
        return new Feed
        {
            OriginalUrl = "https://example/" + slug,
            FeedUrl = "https://example/" + slug,
            Slug = slug,
            Title = "Notifier Feed",
            Type = FeedType.Rss,
            DateAddedUtc = DateTime.UtcNow,
        };
    }
}
