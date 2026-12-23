namespace VibeCast.Data;

internal sealed class Feed
{
    public int Id { get; set; }

    /// <summary>What the user pasted when adding the feed.</summary>
    public required string OriginalUrl { get; set; }

    /// <summary>
    /// The URL actually fetched on refresh. For YouTube this is the resolved
    /// videos.xml URL (channel_id=, playlist_id=UULF... with ExcludeShorts, or
    /// playlist_id=PL... for user-created playlist feeds).
    /// </summary>
    public required string FeedUrl { get; set; }

    public FeedType Type { get; set; }

    public string? Title { get; set; }

    /// <summary>Filesystem-safe folder name under downloads/, unique, assigned once and stable.</summary>
    public required string Slug { get; set; }

    public string? ArtworkUrl { get; set; }

    /// <summary>
    /// Filename of the downloaded artwork under downloads/&lt;slug&gt;/, e.g. "cover.jpg".
    /// Null until <see cref="VibeCast.Feeds.FeedArtworkService"/> successfully fetches it.
    /// </summary>
    public string? ArtworkFileName { get; set; }

    /// <summary>
    /// The <see cref="ArtworkUrl"/> value that produced the currently downloaded
    /// <see cref="ArtworkFileName"/>. Compared against the live <see cref="ArtworkUrl"/>
    /// on each refresh so <see cref="VibeCast.Feeds.FeedArtworkService"/> knows to
    /// re-download when the feed's cover art URL changes.
    /// </summary>
    public string? ArtworkDownloadedUrl { get; set; }

    /// <summary>
    /// "#rrggbb" accent sampled from the cover art and normalized for contrast (see
    /// <see cref="VibeCast.Feeds.AccentColor"/>). Null until an open page has sampled the
    /// current <see cref="ArtworkFileName"/>; reset whenever new artwork is downloaded.
    /// </summary>
    public string? AccentColor { get; set; }

    /// <summary>YouTube only: swaps the feed URL to the UULF long-form playlist (excludes Shorts).</summary>
    public bool ExcludeShorts { get; set; }

    /// <summary>
    /// User-paused: the feed is skipped entirely by refresh (both the periodic timer and
    /// "Refresh all") and never auto-downloads. Existing episodes and downloaded files are
    /// left alone -- pausing is a "stop pulling new stuff", not a retention action.
    /// </summary>
    public bool IsPaused { get; set; }

    /// <summary>Per-feed override of the global auto-download-all-new default.</summary>
    public bool AutoDownloadEnabled { get; set; } = true;

    /// <summary>
    /// Per-feed override of the 90-day auto-download cutoff. Null means "download
    /// all" (no age limit). Evaluated at ingest against PublishedAtUtc.
    /// </summary>
    public int? AutoDownloadMaxAgeDays { get; set; } = 90;

    /// <summary>
    /// Per-feed override of the keep-last-N backstop (caps downloaded files on disk,
    /// not DB rows -- additive model keeps every record forever). Null means "use the
    /// global default" (<see cref="VibeCast.AppHost.AppConfig.DefaultKeepLastCount"/>).
    /// 0 disables the backstop for this feed. RSS only -- YouTube never downloads files.
    /// </summary>
    public int? KeepLastCount { get; set; }

    public DateTime DateAddedUtc { get; set; }

    public DateTime? LastRefreshedUtc { get; set; }

    /// <summary>
    /// The error from the most recent refresh attempt, if it failed; null after a
    /// successful refresh. Feed-health surface for the Feeds page -- distinct from
    /// LastRefreshedUtc, which only tracks when a refresh was last attempted.
    /// </summary>
    public string? LastRefreshError { get; set; }

    public List<Episode> Episodes { get; set; } = [];
}
