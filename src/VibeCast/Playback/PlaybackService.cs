using Microsoft.EntityFrameworkCore;
using VibeCast.AppHost;
using VibeCast.Data;
using VibeCast.Downloads;
using VibeCast.Episodes;

namespace VibeCast.Playback;

/// <summary>
/// Scoped per circuit. Holds what the persistent "now playing" bar (NowPlaying.razor,
/// hosted in MainLayout so it survives page navigation) is currently showing.
/// RSS play is download-first (CLAUDE.md): if the episode isn't downloaded yet,
/// this queues it and starts playback automatically once <see cref="DownloadProgressTracker"/>
/// reports it complete, rather than streaming straight from the enclosure URL.
/// </summary>
internal sealed class PlaybackService : IDisposable
{
    private readonly IDbContextFactory<AppDbContext> dbContextFactory;
    private readonly DownloadQueue downloadQueue;
    private readonly DownloadProgressTracker progressTracker;
    private readonly EpisodeStateService episodeStateService;
    private readonly AppConfig config;
    private int? pendingPlayEpisodeId;

    public PlaybackService(
        IDbContextFactory<AppDbContext> dbContextFactory,
        DownloadQueue downloadQueue,
        DownloadProgressTracker progressTracker,
        EpisodeStateService episodeStateService,
        AppConfig config)
    {
        this.dbContextFactory = dbContextFactory;
        this.downloadQueue = downloadQueue;
        this.progressTracker = progressTracker;
        this.episodeStateService = episodeStateService;
        this.config = config;
        progressTracker.Changed += OnDownloadProgressChanged;
    }

    public event Action? Changed;

    public PlaybackState? Current { get; private set; }

    /// <summary>True while the player is actually playing <see cref="Current"/> (not paused or loading).</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>Raised when <see cref="IsPlaying"/> flips.</summary>
    public event Action? PlayingChanged;

    /// <summary>
    /// Raised when another component asks the player to pause/resume what it has loaded.
    /// Asking to play the loaded episode again wouldn't: the player only reacts to a
    /// different one.
    /// </summary>
    public event Action? ToggleRequested;

    public void RequestToggle() => ToggleRequested?.Invoke();

    /// <summary>The player reporting its own state.</summary>
    public void ReportPlaying(bool playing)
    {
        if (IsPlaying != playing)
        {
            IsPlaying = playing;
            PlayingChanged?.Invoke();
        }
    }

    /// <summary>True while a Play click is waiting on a queued/in-flight download.</summary>
    public bool IsAwaitingDownload => pendingPlayEpisodeId is not null;

    /// <summary>True while <paramref name="episodeId"/> is the one a Play click is waiting on.</summary>
    public bool IsAwaiting(int episodeId) => pendingPlayEpisodeId == episodeId;

    /// <summary>
    /// Set when a download a Play click was waiting on failed or was canceled, so the
    /// UI can show why instead of hanging on "will play when ready". Cleared when the
    /// user dismisses it or starts another play.
    /// </summary>
    public string? PendingPlayError { get; private set; }

    /// <summary>Dismisses the <see cref="PendingPlayError"/> banner.</summary>
    public void DismissPendingPlayError()
    {
        if (PendingPlayError is not null)
        {
            PendingPlayError = null;
            Changed?.Invoke();
        }
    }

    public async Task RequestPlayRssAsync(int episodeId, CancellationToken ct)
    {
        PendingPlayError = null;

        await using var db = await dbContextFactory.CreateDbContextAsync(ct);
        var episode = await db.Episodes.Include(e => e.Feed).FirstOrDefaultAsync(e => e.Id == episodeId, ct);
        if (episode is null || episode.EnclosureUrl is null)
        {
            return;
        }

        if (episode.IsDownloaded && episode.DownloadedFileName is not null)
        {
            pendingPlayEpisodeId = null;
            SetCurrent(BuildRssState(episode));
            return;
        }

        pendingPlayEpisodeId = episodeId;
        Changed?.Invoke();
        var feedTitle = episode.Feed.Title ?? episode.Feed.OriginalUrl;
        downloadQueue.Enqueue(episode.Id, episode.Title, feedTitle);
    }

    public async Task PlayYouTubeAsync(int episodeId, CancellationToken ct)
    {
        PendingPlayError = null;

        await using var db = await dbContextFactory.CreateDbContextAsync(ct);
        var episode = await db.Episodes.Include(e => e.Feed).FirstOrDefaultAsync(e => e.Id == episodeId, ct);
        if (episode is null || episode.YouTubeVideoId is null)
        {
            return;
        }

        pendingPlayEpisodeId = null;
        var feedTitle = episode.Feed.Title ?? episode.Feed.OriginalUrl;
        SetCurrent(new PlaybackState(
            episode.Id,
            episode.Title,
            feedTitle,
            IsRss: false,
            MediaUrl: null,
            YouTubeVideoId: episode.YouTubeVideoId,
            ExternalTarget: $"https://www.youtube.com/watch?v={episode.YouTubeVideoId}",
            InitialPositionSeconds: episode.PlaybackPositionSeconds,
            StartAtEnd: IsAtEnd(episode),
            IsVideo: true,
            ArtworkUrl: BuildArtworkUrl(episode.Feed),
            AccentColor: episode.Feed.AccentColor));
    }

    /// <summary>
    /// Raised after a pause/stop/end save lands (not the periodic in-play save), with the
    /// episode id and saved position, so the episode list can refresh its resume badge.
    /// </summary>
    public event Action<int, int>? PositionSaved;

    /// <summary>
    /// Persists the resume position of an unplayed episode. <paramref name="notify"/>
    /// raises <see cref="PositionSaved"/>; the ~5 s periodic save passes false so the
    /// episode list doesn't re-render on every tick while something is playing.
    /// </summary>
    public async Task SavePositionAsync(int episodeId, int positionSeconds, bool notify, CancellationToken ct)
    {
        var saved = await episodeStateService.SavePlaybackPositionAsync(episodeId, positionSeconds, ct);
        if (saved && notify)
        {
            PositionSaved?.Invoke(episodeId, positionSeconds);
        }
    }

    /// <summary>
    /// Raised after an episode played through to the end was flagged watched (its resume
    /// position reset to 0), so the episode list can swap the position badge for "Watched".
    /// </summary>
    public event Action<int>? Watched;

    /// <summary>Flags the episode the player just finished as watched; see <see cref="Watched"/>.</summary>
    public async Task MarkWatchedAsync(int episodeId, CancellationToken ct)
    {
        if (await episodeStateService.MarkWatchedAsync(episodeId, ct))
        {
            Watched?.Invoke(episodeId);
        }
    }

    /// <summary>
    /// Called when the in-app player reaches the end of the current episode. Only
    /// acts if the user opted into auto-mark-on-completion (default off) -- on
    /// *open* would delete the RSS file out from under the player, but completion
    /// is safe since playback is done. Clears the bar afterward since an RSS file
    /// marked played no longer exists to keep playing.
    /// </summary>
    public async Task HandlePlaybackEndedAsync(CancellationToken ct)
    {
        if (!config.AutoMarkOnCompletion || Current is not { } current)
        {
            return;
        }

        await episodeStateService.MarkAsPlayedAsync(current.EpisodeId, ct);
        Stop();
    }

    public void Stop()
    {
        pendingPlayEpisodeId = null;
        PendingPlayError = null;
        Current = null;
        ReportPlaying(false);
        Changed?.Invoke();
    }

    private void SetCurrent(PlaybackState state)
    {
        Current = state;
        Changed?.Invoke();
    }

    private static PlaybackState BuildRssState(Episode episode)
    {
        var feedTitle = episode.Feed.Title ?? episode.Feed.OriginalUrl;
        var filePath = Path.Combine(AppPaths.DownloadsDirectory, episode.Feed.Slug, episode.DownloadedFileName!);
        return new PlaybackState(
            episode.Id,
            episode.Title,
            feedTitle,
            IsRss: true,
            MediaUrl: $"/media/episodes/{episode.Id}",
            YouTubeVideoId: null,
            ExternalTarget: filePath,
            InitialPositionSeconds: episode.PlaybackPositionSeconds,
            StartAtEnd: IsAtEnd(episode),
            IsVideo: episode.EnclosureMediaType is { } mediaType && mediaType.StartsWith("video/", StringComparison.OrdinalIgnoreCase),
            ArtworkUrl: BuildArtworkUrl(episode.Feed),
            AccentColor: episode.Feed.AccentColor);
    }

    // Finishing resets the position to 0, so a non-zero one means the user seeked back since.
    private static bool IsAtEnd(Episode episode) =>
        episode.IsWatched && episode.PlaybackPositionSeconds == 0;

    private static string? BuildArtworkUrl(Feed feed) =>
        feed.ArtworkFileName is null ? null : $"/media/feeds/{feed.Id}/artwork";

    private void OnDownloadProgressChanged()
    {
        if (pendingPlayEpisodeId is not { } episodeId)
        {
            return;
        }

        var snapshot = progressTracker.Get(episodeId);
        if (snapshot is null)
        {
            return;
        }

        switch (snapshot.Status)
        {
            case DownloadStatus.Completed:
                pendingPlayEpisodeId = null;
                _ = LoadAndPlayAsync(episodeId);
                break;

            // The download the Play click was waiting on won't arrive. Clear the
            // pending state and surface why, so the "will play when ready" banner
            // doesn't hang forever (its only other exit was playing something else).
            case DownloadStatus.Failed:
            case DownloadStatus.Canceled:
                pendingPlayEpisodeId = null;
                PendingPlayError = snapshot.Status == DownloadStatus.Failed
                    ? $"Couldn't download this episode{(snapshot.ErrorMessage is { } msg ? $": {msg}" : ".")}"
                    : "Download canceled.";
                Changed?.Invoke();
                break;
        }
    }

    private async Task LoadAndPlayAsync(int episodeId)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(CancellationToken.None);
        var episode = await db.Episodes.Include(e => e.Feed).FirstOrDefaultAsync(e => e.Id == episodeId);
        if (episode is { IsDownloaded: true, DownloadedFileName: not null })
        {
            SetCurrent(BuildRssState(episode));
        }
    }

    public void Dispose() => progressTracker.Changed -= OnDownloadProgressChanged;
}
