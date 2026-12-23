using System.Globalization;

namespace VibeCast.Feeds;

/// <summary>
/// Turns a color picked from a feed's cover art into one the UI can safely use as that
/// feed's accent. The pick itself happens in the browser (js/coverAccent.js): covers are
/// untrusted images, and the browser already decodes them in its sandbox. Whatever comes
/// back is parsed and re-emitted here, never stored or rendered verbatim.
/// <para>
/// A stored accent is always bright enough to carry near-black text and to read as text on
/// the dark theme's grounds; <see cref="DeepShade"/> gives the same hue dark enough to read
/// on the light theme's.
/// </para>
/// </summary>
internal static class AccentColor
{
    /// <summary>The brand cyan: used until a cover has been sampled, and for covers with no real color in them.</summary>
    public const string Default = "#46c8ff";

    // Relative luminance (WCAG) bounds. The floor keeps #0b0d14 text on the accent, and the
    // accent on the dark theme's surfaces, above 4.5:1; the ceiling stops a pale cover from
    // washing out to near-white. The deep ceiling is 4.5:1 on the light theme's gray panel.
    private const double MinLuminance = 0.29;
    private const double MaxLuminance = 0.62;
    private const double MaxDeepLuminance = 0.14;

    private const double MinSourceSaturation = 0.12;
    private const double MinSaturation = 0.62;

    /// <summary>
    /// The usable accent for a sampled "#rrggbb", or null when the input isn't one or is
    /// too gray to have a hue worth keeping.
    /// </summary>
    public static string? Normalize(string? sampled)
    {
        if (!TryParse(sampled, out var red, out var green, out var blue))
        {
            return null;
        }

        var (hue, saturation, lightness) = ToHsl(red, green, blue);
        if (saturation < MinSourceSaturation)
        {
            return null;
        }

        saturation = Math.Max(saturation, MinSaturation);
        var luminance = Luminance(FromHsl(hue, saturation, lightness));
        if (luminance is < MinLuminance or > MaxLuminance)
        {
            lightness = LightnessFor(hue, saturation, Math.Clamp(luminance, MinLuminance, MaxLuminance));
        }

        return ToHex(FromHsl(hue, saturation, lightness));
    }

    /// <summary>The accent's hue darkened until it reads as text on the light theme.</summary>
    public static string DeepShade(string accent)
    {
        if (!TryParse(accent, out var red, out var green, out var blue))
        {
            return DeepShade(Default);
        }

        var (hue, saturation, lightness) = ToHsl(red, green, blue);
        return Luminance((red, green, blue)) <= MaxDeepLuminance
            ? ToHex((red, green, blue))
            : ToHex(FromHsl(hue, saturation, Math.Min(lightness, LightnessFor(hue, saturation, MaxDeepLuminance))));
    }

    /// <summary>
    /// Inline style that scopes the feed-accent custom properties to an element, or null to
    /// inherit the stylesheet's brand defaults. Re-parses the value so nothing but a plain
    /// hex color can reach the style attribute.
    /// </summary>
    public static string? ToStyle(string? accent) =>
        TryParse(accent, out var red, out var green, out var blue)
            ? $"--feed-accent:{ToHex((red, green, blue))};--feed-accent-deep:{DeepShade(accent!)}"
            : null;

    internal static double Luminance((double Red, double Green, double Blue) color)
    {
        return (0.2126 * Linear(color.Red)) + (0.7152 * Linear(color.Green)) + (0.0722 * Linear(color.Blue));

        static double Linear(double channel) =>
            channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }

    internal static bool TryParse(string? hex, out double red, out double green, out double blue)
    {
        (red, green, blue) = (0, 0, 0);
        if (hex is not { Length: 7 } || hex[0] != '#'
            || !int.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value))
        {
            return false;
        }

        red = ((value >> 16) & 0xFF) / 255.0;
        green = ((value >> 8) & 0xFF) / 255.0;
        blue = (value & 0xFF) / 255.0;
        return true;
    }

    // For a fixed hue and saturation, luminance only rises with lightness, so bisect.
    private static double LightnessFor(double hue, double saturation, double targetLuminance)
    {
        var (low, high) = (0.0, 1.0);
        for (var i = 0; i < 24; i++)
        {
            var middle = (low + high) / 2;
            if (Luminance(FromHsl(hue, saturation, middle)) < targetLuminance)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return (low + high) / 2;
    }

    private static (double Hue, double Saturation, double Lightness) ToHsl(double red, double green, double blue)
    {
        var max = Math.Max(red, Math.Max(green, blue));
        var min = Math.Min(red, Math.Min(green, blue));
        var lightness = (max + min) / 2;
        var delta = max - min;
        if (delta == 0)
        {
            return (0, 0, lightness);
        }

        var saturation = delta / (1 - Math.Abs((2 * lightness) - 1));
        var sector = max == red ? ((green - blue) / delta + 6) % 6
            : max == green ? ((blue - red) / delta) + 2
            : ((red - green) / delta) + 4;
        return (sector / 6, saturation, lightness);
    }

    private static (double Red, double Green, double Blue) FromHsl(double hue, double saturation, double lightness)
    {
        var chroma = saturation * Math.Min(lightness, 1 - lightness);
        return (Channel(0), Channel(8), Channel(4));

        double Channel(int offset)
        {
            var k = (offset + (hue * 12)) % 12;
            return lightness - (chroma * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)));
        }
    }

    private static string ToHex((double Red, double Green, double Blue) color) =>
        $"#{ToByte(color.Red):x2}{ToByte(color.Green):x2}{ToByte(color.Blue):x2}";

    private static int ToByte(double channel) => (int)Math.Round(Math.Clamp(channel, 0, 1) * 255);
}
