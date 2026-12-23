using VibeCast.Downloads;

namespace VibeCast.Episodes;

internal enum EpisodeStatusKind
{
    Archived,
    Upcoming,
    Queued,
    Downloading,
    DownloadFailed,
    InProgress,
    Watched,
    Ready,
    Streaming,
    NotDownloaded,
}

/// <summary>What <see cref="EpisodeStatus.For"/> needs to know about an episode.</summary>
internal sealed record EpisodeStatusFacts(
    bool IsYouTube,
    bool IsShort,
    bool IsOnDisk,
    bool IsArchived,
    bool IsWatched,
    int? DurationSeconds,
    int ResumeSeconds,
    DateTime? ScheduledStartUtc);

/// <summary>
/// The one thing worth saying about an episode in the library list, picked in order of what
/// the user would act on: a live download, then an unaired premiere, the archive, a resume
/// position, and finally how the episode plays (from disk, or streamed).
/// </summary>
/// <param name="Percent">Progress to draw as a bar (listened or downloaded), or null for none.</param>
internal sealed record EpisodeStatus(EpisodeStatusKind Kind, string Text, double? Percent = null)
{
    public static EpisodeStatus For(EpisodeStatusFacts episode, DownloadProgressSnapshot? download)
    {
        switch (download?.Status)
        {
            case DownloadStatus.Queued:
                return new(EpisodeStatusKind.Queued, "Waiting to download");
            case DownloadStatus.Downloading:
                return download.PercentComplete is { } percent
                    ? new(EpisodeStatusKind.Downloading, $"Downloading, {percent}%", percent)
                    : new(EpisodeStatusKind.Downloading, "Downloading");
            case DownloadStatus.Failed:
                return new(EpisodeStatusKind.DownloadFailed, "Download failed");
        }

        if (episode.ScheduledStartUtc is { } start)
        {
            return new(EpisodeStatusKind.Upcoming, $"Airs {start.ToLocalTime():MMM d, h:mm tt}");
        }

        if (episode.IsArchived)
        {
            return new(EpisodeStatusKind.Archived, episode.IsWatched ? "Archived, finished" : "Archived");
        }

        if (episode.ResumeSeconds > 0)
        {
            // Without a duration (some feeds omit it) there's no "left" to work out.
            return episode.DurationSeconds is { } duration && duration > episode.ResumeSeconds
                ? new(EpisodeStatusKind.InProgress, $"{FormatDuration(duration - episode.ResumeSeconds)} left", episode.ResumeSeconds * 100.0 / duration)
                : new(EpisodeStatusKind.InProgress, $"{FormatDuration(episode.ResumeSeconds)} in");
        }

        var length = episode.DurationSeconds is { } seconds ? $", {FormatDuration(seconds)}" : string.Empty;
        if (episode.IsWatched)
        {
            return new(EpisodeStatusKind.Watched, $"Finished{length}");
        }

        if (episode.IsYouTube)
        {
            return new(EpisodeStatusKind.Streaming, (episode.IsShort ? "Short" : "YouTube") + length);
        }

        // The list row can predate a download that has just landed.
        return episode.IsOnDisk || download?.Status == DownloadStatus.Completed
            ? new(EpisodeStatusKind.Ready, $"Ready{length}")
            : new(EpisodeStatusKind.NotDownloaded, $"Not downloaded{length}");
    }

    /// <summary>A length the way people say it: "48 sec", "34 min", "1 hr 2 min".</summary>
    public static string FormatDuration(int seconds)
    {
        if (seconds < 60)
        {
            return $"{Math.Max(0, seconds)} sec";
        }

        var minutes = (int)Math.Round(seconds / 60.0, MidpointRounding.AwayFromZero);
        return minutes < 60 ? $"{minutes} min"
            : minutes % 60 == 0 ? $"{minutes / 60} hr"
            : $"{minutes / 60} hr {minutes % 60} min";
    }
}
