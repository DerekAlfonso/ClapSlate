using System.Globalization;

namespace ClapSlate.Core;

/// <summary>Formatting and numbering rules used by the slate. Pure functions; unit-tested.</summary>
public static class SlateFormat
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Common camera frame rates offered in the FPS picker.</summary>
    public static readonly double[] CommonFrameRates =
        [23.976, 24, 25, 29.97, 30, 47.952, 48, 50, 59.94, 60, 100, 119.88, 120];

    /// <summary>YYYY.MM.DD</summary>
    public static string Date(DateTime t) => t.ToString("yyyy'.'MM'.'dd", Inv);

    /// <summary>Clock style used for on-screen times (set from Settings).</summary>
    public static bool DisplayUse24Hour { get; set; } = true;

    /// <summary>24-hour "HH:mm:ss.fff" or 12-hour "hh:mm:ss.fff AM".</summary>
    public static string Time(DateTime t, bool use24Hour = true) => use24Hour
        ? t.ToString("HH':'mm':'ss'.'fff", Inv)
        : t.ToString("hh':'mm':'ss'.'fff tt", Inv);

    /// <summary>"23.976", "24", "29.97" — no trailing zeros.</summary>
    public static string Fps(double fps) => fps.ToString("0.###", Inv);

    /// <summary>
    /// Time-of-day timecode HH:MM:SS:FF at the given rate. Fractional rates use their
    /// nominal integer base (23.976 → 24, 29.97 → 30) as camera TOD timecode does.
    /// </summary>
    public static string Timecode(DateTime t, double fps)
    {
        int nominal = fps <= 0 ? 0 : (int)Math.Round(fps);
        int frame = nominal == 0 ? 0 : Math.Min(nominal - 1, t.Millisecond * nominal / 1000);
        return string.Create(Inv, $"{t.Hour:00}:{t.Minute:00}:{t.Second:00}:{Frames(frame, nominal)}");
    }

    /// <summary>
    /// The frame field, zero-padded to the digits of the highest frame at this rate (at least two), so the
    /// timecode keeps one length while it counts: 120 fps shows 000-119, not 0-119.
    /// </summary>
    static string Frames(int frame, int nominal)
    {
        int digits = Math.Max(2, (Math.Max(1, nominal) - 1).ToString(Inv).Length);
        return frame.ToString(Inv).PadLeft(digits, '0');
    }

    /// <summary>
    /// Generated (free-run) timecode for the time elapsed since it was started at 00:00:00:00, at the same
    /// nominal rate as <see cref="Timecode"/>. With <paramref name="showHours"/> off it is MM:SS:FF, and the
    /// minutes keep counting past 59 (e.g. 75:12:03) so an hour is never silently hidden.
    /// </summary>
    public static string GeneratedTimecode(TimeSpan elapsed, double fps, bool showHours)
    {
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        int nominal = fps <= 0 ? 0 : (int)Math.Round(fps);
        int frame = nominal == 0 ? 0 : Math.Min(nominal - 1, elapsed.Milliseconds * nominal / 1000);
        return showHours
            ? string.Create(Inv, $"{(int)elapsed.TotalHours % 24:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}:{Frames(frame, nominal)}")
            : string.Create(Inv, $"{(int)elapsed.TotalMinutes:00}:{elapsed.Seconds:00}:{Frames(frame, nominal)}");
    }

    /// <summary>
    /// The first value in the same style as <paramref name="label"/>: "A" for lettered
    /// shots ("C" → "A", "c" → "a"), otherwise "1".
    /// </summary>
    public static string First(string? label)
    {
        var s = (label ?? "").Trim();
        if (s.Length > 0 && s.All(char.IsAsciiLetter)) return char.IsLower(s[0]) ? "a" : "A";
        return "1";
    }

    /// <summary>
    /// "Next" value for a scene or shot label. Increments the trailing number
    /// (keeping any prefix and zero padding: "12" → "13", "S09" → "S10"), or the trailing
    /// letter when the label ends in one ("12A" → "12B", "A" → "B", "Z" → "AA").
    /// Blank becomes "1".
    /// </summary>
    public static string Increment(string? label)
    {
        var s = (label ?? "").Trim();
        if (s.Length == 0) return "1";

        int end = s.Length;
        if (char.IsAsciiDigit(s[end - 1]))
        {
            int start = end;
            while (start > 0 && char.IsAsciiDigit(s[start - 1])) start--;
            var digits = s[start..end];
            var next = (System.Numerics.BigInteger.Parse(digits, Inv) + 1).ToString(Inv);
            return s[..start] + next.PadLeft(digits.Length, '0');
        }

        if (char.IsAsciiLetter(s[end - 1]))
        {
            // Treat the trailing run of letters like a spreadsheet column: A..Z, AA..
            int start = end;
            while (start > 0 && char.IsAsciiLetter(s[start - 1])) start--;
            var letters = s[start..end].ToCharArray();
            int i = letters.Length - 1;
            while (i >= 0)
            {
                char c = letters[i];
                bool upper = char.IsUpper(c);
                if (char.ToUpperInvariant(c) != 'Z') { letters[i] = (char)(c + 1); break; }
                letters[i] = upper ? 'A' : 'a';
                i--;
            }
            var result = new string(letters);
            if (i < 0) result = (char.IsUpper(letters[0]) ? "A" : "a") + result;
            return s[..start] + result;
        }

        return s + "1";
    }
}
