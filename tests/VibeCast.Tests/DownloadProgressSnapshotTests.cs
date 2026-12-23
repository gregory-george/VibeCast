using VibeCast.Downloads;
using Xunit;

namespace VibeCast.Tests;

public class DownloadProgressSnapshotTests
{
    private static DownloadProgressSnapshot Snapshot(DownloadStatus status, long bytes = 0, long? total = null) =>
        new(EpisodeId: 1, EpisodeTitle: "Ep", FeedTitle: "Feed", status, bytes, total, ErrorMessage: null);

    // DownloadStatus is internal, so it can't be a public [Theory] parameter -- each
    // non-downloading status gets its own fact instead.
    [Fact]
    public void FormatProgress_Queued_IsEmpty() =>
        Assert.Equal(string.Empty, Snapshot(DownloadStatus.Queued).FormatProgress());

    [Fact]
    public void FormatProgress_Completed_IsEmpty() =>
        Assert.Equal(string.Empty, Snapshot(DownloadStatus.Completed).FormatProgress());

    [Fact]
    public void FormatProgress_Failed_IsEmpty() =>
        Assert.Equal(string.Empty, Snapshot(DownloadStatus.Failed).FormatProgress());

    [Fact]
    public void FormatProgress_Canceled_IsEmpty() =>
        Assert.Equal(string.Empty, Snapshot(DownloadStatus.Canceled).FormatProgress());

    [Fact]
    public void FormatProgress_WithKnownTotal_ShowsPercent()
    {
        var result = Snapshot(DownloadStatus.Downloading, bytes: 5 * 1024 * 1024, total: 10 * 1024 * 1024).FormatProgress();
        // Percent is culture-independent; the MB figures use current-culture formatting.
        Assert.StartsWith("50%", result);
        Assert.Contains("MB", result);
    }

    [Fact]
    public void FormatProgress_WithUnknownTotal_ShowsBytesOnly_NoPercent()
    {
        var result = Snapshot(DownloadStatus.Downloading, bytes: 3 * 1024 * 1024, total: null).FormatProgress();
        Assert.DoesNotContain("%", result);
        Assert.EndsWith("MB", result);
    }

    [Theory]
    [InlineData(5L, 10L, 50)]
    [InlineData(0L, 10L, 0)]
    // A server that under-declares its size must not push a progress bar past the end.
    [InlineData(15L, 10L, 100)]
    [InlineData(5L, 0L, null)]
    [InlineData(5L, null, null)]
    public void PercentComplete_IsWholePercentOfKnownTotal(long bytes, long? total, int? expected) =>
        Assert.Equal(expected, Snapshot(DownloadStatus.Downloading, bytes, total).PercentComplete);
}
