using VibeCast.Downloads;
using VibeCast.Episodes;
using Xunit;

namespace VibeCast.Tests;

public class EpisodeStatusTests
{
    private static readonly EpisodeStatusFacts Podcast = new(
        IsYouTube: false, IsShort: false, IsOnDisk: true, IsArchived: false, IsWatched: false,
        DurationSeconds: 3600, ResumeSeconds: 0, ScheduledStartUtc: null);

    private static DownloadProgressSnapshot Download(DownloadStatus status, long bytes = 0, long? total = null) =>
        new(EpisodeId: 1, EpisodeTitle: "Ep", FeedTitle: "Feed", status, bytes, total, ErrorMessage: null);

    [Fact]
    public void OnDisk_IsReady() =>
        Assert.Equal(new(EpisodeStatusKind.Ready, "Ready, 1 hr"), EpisodeStatus.For(Podcast, null));

    [Fact]
    public void NotOnDisk_SaysSo() =>
        Assert.Equal(EpisodeStatusKind.NotDownloaded, EpisodeStatus.For(Podcast with { IsOnDisk = false }, null).Kind);

    [Fact]
    public void DownloadThatJustLanded_IsReadyBeforeTheRowReloads() =>
        Assert.Equal(EpisodeStatusKind.Ready, EpisodeStatus.For(Podcast with { IsOnDisk = false }, Download(DownloadStatus.Completed)).Kind);

    [Fact]
    public void ResumePosition_ShowsTimeLeftAndProgress() =>
        Assert.Equal(
            new(EpisodeStatusKind.InProgress, "45 min left", 25),
            EpisodeStatus.For(Podcast with { ResumeSeconds = 900 }, null));

    [Fact]
    public void ResumePosition_WithoutADuration_ShowsTimeIn() =>
        Assert.Equal(
            new(EpisodeStatusKind.InProgress, "15 min in"),
            EpisodeStatus.For(Podcast with { ResumeSeconds = 900, DurationSeconds = null }, null));

    [Fact]
    public void LiveDownload_WinsOverEverything()
    {
        var status = EpisodeStatus.For(Podcast with { ResumeSeconds = 900 }, Download(DownloadStatus.Downloading, 30, 100));
        Assert.Equal(new(EpisodeStatusKind.Downloading, "Downloading, 30%", 30), status);
    }

    [Fact]
    public void UnairedPremiere_IsUpcoming() =>
        Assert.Equal(
            EpisodeStatusKind.Upcoming,
            EpisodeStatus.For(Podcast with { IsYouTube = true, DurationSeconds = null, ScheduledStartUtc = DateTime.UtcNow.AddDays(1) }, null).Kind);

    [Fact]
    public void Archived_WinsOverResumePosition() =>
        Assert.Equal(EpisodeStatusKind.Archived, EpisodeStatus.For(Podcast with { IsArchived = true, ResumeSeconds = 900 }, null).Kind);

    [Fact]
    public void Watched_IsFinished() =>
        Assert.Equal(new(EpisodeStatusKind.Watched, "Finished, 1 hr"), EpisodeStatus.For(Podcast with { IsWatched = true }, null));

    [Theory]
    [InlineData(0, "0 sec")]
    [InlineData(48, "48 sec")]
    [InlineData(60, "1 min")]
    [InlineData(3599, "1 hr")]
    [InlineData(3600, "1 hr")]
    [InlineData(3720, "1 hr 2 min")]
    public void FormatDuration_ReadsNaturally(int seconds, string expected) =>
        Assert.Equal(expected, EpisodeStatus.FormatDuration(seconds));
}
