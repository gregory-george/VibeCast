namespace VibeCast.Downloads;

internal sealed record DownloadProgressSnapshot(
    int EpisodeId,
    string EpisodeTitle,
    string FeedTitle,
    DownloadStatus Status,
    long BytesDownloaded,
    long? TotalBytes,
    string? ErrorMessage)
{
    /// <summary>Whole percent downloaded, or null when the server didn't declare a size.</summary>
    public int? PercentComplete =>
        TotalBytes is { } total && total > 0 ? (int)Math.Min(100, BytesDownloaded * 100 / total) : null;

    public string FormatProgress()
    {
        if (Status != DownloadStatus.Downloading)
        {
            return string.Empty;
        }

        var downloadedMb = BytesDownloaded / 1024.0 / 1024.0;
        if (PercentComplete is { } percent)
        {
            var totalMb = TotalBytes!.Value / 1024.0 / 1024.0;
            return $"{percent}% ({downloadedMb:F1} / {totalMb:F1} MB)";
        }

        return $"{downloadedMb:F1} MB";
    }
}
