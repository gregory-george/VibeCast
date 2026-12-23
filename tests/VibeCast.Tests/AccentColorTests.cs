using VibeCast.Feeds;
using Xunit;

namespace VibeCast.Tests;

public class AccentColorTests
{
    // Every hue, from near-black to near-white: whatever a cover yields, the text on and
    // beside the accent has to stay readable.
    [Fact]
    public void Normalize_And_DeepShade_AlwaysMeetTextContrast()
    {
        const double ink = 0x0b / 255.0;
        var inkLuminance = AccentColor.Luminance((ink, 0x0d / 255.0, 0x14 / 255.0));
        var channels = new[] { 0, 51, 102, 153, 204, 255 };

        foreach (var hex in from r in channels from g in channels from b in channels select $"#{r:x2}{g:x2}{b:x2}")
        {
            if (AccentColor.Normalize(hex) is not { } accent)
            {
                continue;
            }

            Assert.True(Contrast(LuminanceOf(accent), inkLuminance) >= 4.5, $"{hex} -> {accent} under near-black text");
            Assert.True(Contrast(1, LuminanceOf(AccentColor.DeepShade(accent))) >= 4.5, $"{hex} -> deep shade on white");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("red")]
    [InlineData("#12345")]
    [InlineData("#gggggg")]
    [InlineData("#fff;}x")]
    [InlineData("#808080")]
    [InlineData("#000000")]
    [InlineData("#ffffff")]
    public void Normalize_RejectsNonColorsAndGrays(string? sampled) =>
        Assert.Null(AccentColor.Normalize(sampled));

    [Fact]
    public void Normalize_IsStable()
    {
        var once = AccentColor.Normalize("#7a1020");
        Assert.Equal(once, AccentColor.Normalize(once));
    }

    [Fact]
    public void ToStyle_EmitsOnlyPlainHexColors()
    {
        Assert.Null(AccentColor.ToStyle(null));
        Assert.Null(AccentColor.ToStyle("url(//x)"));
        Assert.Matches("^--feed-accent:#[0-9a-f]{6};--feed-accent-deep:#[0-9a-f]{6}$", AccentColor.ToStyle(AccentColor.Default)!);
    }

    private static double LuminanceOf(string hex)
    {
        Assert.True(AccentColor.TryParse(hex, out var red, out var green, out var blue));
        return AccentColor.Luminance((red, green, blue));
    }

    private static double Contrast(double a, double b) => (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
}
