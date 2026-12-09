namespace VibeCast.Data;

/// <summary>
/// One row of the Event Log page: a user-visible change to an episode or feed. Feed and
/// episode titles are snapshotted and the ids carry no foreign key, so the history
/// survives a feed deletion (which wipes the feed and episode rows) and later renames.
/// Entries are added to the same DbContext as the change they describe, so they commit
/// in the same SaveChanges; <see cref="VibeCast.EventLog.EventLogNotifier"/> tells open
/// Event Log pages once they land.
/// </summary>
internal sealed class EventLogEntry
{
    public int Id { get; set; }

    public DateTime OccurredAtUtc { get; set; }

    public EventKind Kind { get; set; }

    public int? FeedId { get; set; }

    public string? FeedTitle { get; set; }

    /// <summary>Null for feed-level events.</summary>
    public int? EpisodeId { get; set; }

    /// <summary>Null for feed-level events.</summary>
    public string? EpisodeTitle { get; set; }

    /// <summary>Optional context, e.g. "Mark all as played" or a download's error message.</summary>
    public string? Detail { get; set; }

    /// <summary>An episode event. The episode must already have its database id.</summary>
    public static EventLogEntry ForEpisode(EventKind kind, Episode episode, Feed feed, string? detail = null) => new()
    {
        OccurredAtUtc = DateTime.UtcNow,
        Kind = kind,
        FeedId = feed.Id,
        FeedTitle = feed.Title ?? feed.OriginalUrl,
        EpisodeId = episode.Id,
        EpisodeTitle = episode.Title,
        Detail = detail,
    };

    /// <summary>A feed-level event. The feed must already have its database id.</summary>
    public static EventLogEntry ForFeed(EventKind kind, Feed feed, string? detail = null) => new()
    {
        OccurredAtUtc = DateTime.UtcNow,
        Kind = kind,
        FeedId = feed.Id,
        FeedTitle = feed.Title ?? feed.OriginalUrl,
        Detail = detail,
    };
}
