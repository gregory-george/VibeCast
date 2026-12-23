using System.Text.Json;
using VibeCast.Data;
using VibeCast.Episodes;

namespace VibeCast.AppHost;

internal sealed class AppConfig
{
    // config.json is a single global file, but this instance is a DI singleton mutated
    // and Save()d from multiple Blazor circuits/threads (settings toggles, the now-playing
    // resize handle firing from JS, host port persistence). Serialize every read/write
    // behind one static gate so concurrent saves can't interleave into a corrupt file.
    private static readonly Lock FileGate = new();

    public int? PreferredPort { get; set; }

    /// <summary>
    /// When the in-app player reaches the end of an episode, automatically mark it
    /// played (RSS: deletes the file too) instead of requiring a manual click.
    /// Default off.
    /// </summary>
    public bool AutoMarkOnCompletion { get; set; }

    /// <summary>Refresh all feeds automatically each time the app is opened. Default on.</summary>
    public bool RefreshOnOpen { get; set; } = true;

    /// <summary>
    /// Minutes between automatic background refreshes of all feeds while the app is
    /// running (see <see cref="VibeCast.Feeds.PeriodicFeedRefreshService"/>). Default 60;
    /// clamped to 30-180 when used. Separate from <see cref="RefreshOnOpen"/>, which
    /// covers the launch-time refresh.
    /// </summary>
    public int AutoRefreshIntervalMinutes { get; set; } = 60;

    /// <summary>Global keep-last-N backstop, overridable per feed (<see cref="VibeCast.Data.Feed.KeepLastCount"/>).</summary>
    public int DefaultKeepLastCount { get; set; } = 100;

    /// <summary>Global auto-download age cutoff in days, used as the default for newly-added feeds.</summary>
    public int DefaultAutoDownloadMaxAgeDays { get; set; } = 90;

    /// <summary>
    /// On initial RSS subscribe, only the newest N episodes are left active for
    /// auto-download; the rest of the back catalog is pre-archived (see
    /// <see cref="VibeCast.Feeds.FeedSubscriptionService"/>) so a feed with years of
    /// history doesn't flood downloads/disk on day one. Not applied to YouTube: its
    /// feed already returns only ~15 most recent items.
    /// </summary>
    public int InitialActiveEpisodeCount { get; set; } = 15;

    /// <summary>Default "exclude Shorts" setting applied when a new YouTube feed is added.</summary>
    public bool DefaultExcludeShorts { get; set; }

    /// <summary>Starting playback speed for newly-opened episodes (RSS: exact; YouTube: nearest available step).</summary>
    public decimal DefaultPlaybackSpeed { get; set; } = 1.0m;

    /// <summary>
    /// Seconds the left/right arrow keys jump backward/forward during playback (RSS and
    /// YouTube). Default 10.
    /// </summary>
    public int SkipSeconds { get; set; } = 10;

    /// <summary>
    /// Whether closed captions start on for newly-opened YouTube videos. RSS has no
    /// caption tracks to toggle, so this only affects the YouTube embed. Default on.
    /// </summary>
    public bool ClosedCaptionsEnabled { get; set; } = true;

    /// <summary>How many enclosures the download worker streams at once.</summary>
    public int ConcurrentDownloadLimit { get; set; } = 1;

    /// <summary>Show the tray icon (running indicator + Reopen UI + Quit). Default on.</summary>
    public bool TrayEnabled { get; set; } = true;

    /// <summary>
    /// Seconds the host waits with zero open circuits before shutting down (see
    /// <see cref="VibeCast.Shutdown.ShutdownCoordinatorService"/>); survives a quick
    /// refresh/reconnect blip without staying alive indefinitely.
    /// </summary>
    public int GraceWindowSeconds { get; set; } = 10;

    /// <summary>
    /// True once the first-run "create a desktop shortcut?" prompt has been shown
    /// (regardless of answer), so it never asks again. config.json not existing yet
    /// is what identifies first run -- see <see cref="Load"/>.
    /// </summary>
    public bool HasOfferedDesktopShortcut { get; set; }

    /// <summary>
    /// Sticky height (px) of the small (non-theater) now-playing video player, set by
    /// dragging the resize handle (see <see cref="VibeCast.Components.Layout.NowPlaying"/>).
    /// Width follows from the player's aspect ratio. Video only -- audio has no
    /// resizable player, and theater mode is unaffected. Default matches the
    /// stylesheet's original fixed small-player height.
    /// </summary>
    public int VideoPlayerHeightPx { get; set; } = 150;

    /// <summary>
    /// Hide feeds with zero active (non-archived) episodes from the sidebar's feed list
    /// (see <see cref="VibeCast.Components.Layout.Sidebar"/>). Default off.
    /// </summary>
    public bool HideEmptyFeeds { get; set; }

    /// <summary>
    /// Sidebar width picked with the chevron on its edge: true for icons with text,
    /// false for icons only. Default null: not picked yet, so it follows the window width
    /// (see <see cref="VibeCast.Components.Layout.Sidebar"/>).
    /// </summary>
    public bool? SidebarExpanded { get; set; }

    /// <summary>
    /// UI color theme: "Light", "Dark", or "System" (follows the OS via
    /// <c>prefers-color-scheme</c>). Default "System".
    /// </summary>
    public string Theme { get; set; } = "System";

    /// <summary>
    /// Episode list sort order on the library page (see
    /// <see cref="VibeCast.Components.Pages.Home"/>): newest-first when true, oldest-first
    /// when false. Default true (newest-first).
    /// </summary>
    public bool EpisodeSortDescending { get; set; } = true;

    /// <summary>
    /// Episode-list filters on the library page (the "Filters" drop-down; see
    /// <see cref="VibeCast.Episodes.EpisodeFilters"/>), restored on the next launch.
    /// Defaults show the active (unarchived) list. An explicit <c>null</c> in the file
    /// falls back to defaults.
    /// </summary>
    public EpisodeFilters EpisodeFilters { get; set => field = value ?? new(); } = new();

    /// <summary>
    /// Which column the feed table on the Feeds page is sorted by (see
    /// <see cref="VibeCast.Components.Pages.Feeds"/>), so the last-clicked sort is
    /// restored the next time the page opens. Holds one of that page's column keys;
    /// an unrecognized value falls back to title order.
    /// </summary>
    public string FeedSortColumn { get; set; } = "Title";

    /// <summary>Direction for <see cref="FeedSortColumn"/>. Default false (ascending, A-Z by title).</summary>
    public bool FeedSortDescending { get; set; }

    /// <summary>
    /// The keep-last-N limit in force for a feed: its own, else the global one. 0 means no limit.
    /// </summary>
    public int KeepLastFor(Feed feed) => feed.KeepLastCount ?? DefaultKeepLastCount;

    public static AppConfig Load()
    {
        lock (FileGate)
        {
            if (!File.Exists(AppPaths.ConfigFile))
            {
                return new AppConfig();
            }

            try
            {
                var json = File.ReadAllText(AppPaths.ConfigFile);
                return JsonSerializer.Deserialize<AppConfig>(json) ?? new AppConfig();
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                // Corrupt/truncated/locked config falls back to defaults rather than
                // crashing startup. The atomic Save() below makes truncation unlikely,
                // but a half-written file from an older build or external tampering must
                // not take the whole app down.
                return new AppConfig();
            }
        }
    }

    public void Save()
    {
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });

        lock (FileGate)
        {
            // Atomic replace: write a sibling temp file, then move it over the target.
            // A crash mid-write leaves the temp behind (not a truncated config.json), and
            // the move is atomic on the same volume, so a concurrent Load never sees a
            // partially-written file.
            var tempPath = AppPaths.ConfigFile + ".tmp";
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, AppPaths.ConfigFile, overwrite: true);
        }
    }
}
