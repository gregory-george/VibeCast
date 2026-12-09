namespace VibeCast.Data;

/// <summary>
/// What an <see cref="EventLogEntry"/> records. Stored by name (string conversion in
/// AppDbContext), so renaming a member orphans the rows already written under the old
/// name -- add new members rather than renaming.
/// </summary>
internal enum EventKind
{
    /// <summary>Marked as played and moved to the archive (single, bulk, or auto-mark on completion).</summary>
    EpisodeArchived,

    /// <summary>Moved back out of the archive (played flag cleared).</summary>
    EpisodeUnarchived,

    /// <summary>The in-app player reached the end (the "Watched" badge).</summary>
    EpisodeFinished,

    /// <summary>A refresh discovered a new episode. Not logged for the initial subscribe batch.</summary>
    EpisodeAdded,

    DownloadCompleted,

    DownloadFailed,

    /// <summary>A downloaded file was deleted by retention (keep-last-N, or a deferred played-file delete).</summary>
    DownloadRemoved,

    FeedAdded,

    FeedDeleted,

    FeedPaused,

    FeedResumed,
}
