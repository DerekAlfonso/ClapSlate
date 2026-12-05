using ClapSlate.Core;
using Xunit;

namespace ClapSlate.Tests;

public class SlateFormatTests
{
    static readonly DateTime T = new(2026, 3, 7, 21, 5, 9, 42);

    [Fact] public void Date_is_yyyy_dot_mm_dot_dd() => Assert.Equal("2026.03.07", SlateFormat.Date(T));
    [Fact] public void Time_is_24h_with_ms() => Assert.Equal("21:05:09.042", SlateFormat.Time(T));
    [Fact] public void Time_12h_with_ms() => Assert.Equal("09:05:09.042 PM", SlateFormat.Time(T, use24Hour: false));
    [Fact] public void Time_12h_morning() => Assert.Equal("12:00:00.000 AM", SlateFormat.Time(new DateTime(2026, 1, 1), use24Hour: false));

    [Theory]
    [InlineData(24, "21:05:09:01")]       // 42 ms * 24 = frame 1
    [InlineData(23.976, "21:05:09:01")]
    [InlineData(25, "21:05:09:01")]
    [InlineData(60, "21:05:09:02")]
    public void Timecode_uses_nominal_rate(double fps, string expected) =>
        Assert.Equal(expected, SlateFormat.Timecode(T, fps));

    [Fact]
    public void Timecode_last_frame_never_overflows() =>
        Assert.Equal("00:00:00:23", SlateFormat.Timecode(new DateTime(2026, 1, 1, 0, 0, 0, 999), 24));

    [Theory]
    [InlineData(120, 0, "00:00:00:000")]   // frames 000-119: three digits from frame 0
    [InlineData(120, 50, "00:00:00:006")]
    [InlineData(120, 999, "00:00:00:119")]
    [InlineData(100, 999, "00:00:00:99")]  // 100 fps counts 00-99, which already fits two digits
    public void Timecode_pads_frames_to_a_fixed_width(double fps, int ms, string expected) =>
        Assert.Equal(expected, SlateFormat.Timecode(new DateTime(2026, 1, 1, 0, 0, 0, ms), fps));

    [Fact]
    public void Generated_timecode_pads_frames_above_99_fps() =>
        Assert.Equal("00:01:005", SlateFormat.GeneratedTimecode(TimeSpan.FromMilliseconds(1_042), 120, false));

    [Theory]
    [InlineData(0, false, "00:00:00")]
    [InlineData(0, true, "00:00:00:00")]
    [InlineData(61_500, false, "01:01:12")]         // 1 min 1.5 s at 24 fps → frame 12
    [InlineData(3_723_999, true, "01:02:03:23")]    // last frame never overflows
    [InlineData(4_512_000, false, "75:12:00")]      // minutes keep counting past 59 when hours are hidden
    [InlineData(-5_000, true, "00:00:00:00")]       // a clock change before the start clamps to zero
    public void Generated_timecode(int elapsedMs, bool showHours, string expected) =>
        Assert.Equal(expected, SlateFormat.GeneratedTimecode(TimeSpan.FromMilliseconds(elapsedMs), 24, showHours));

    [Theory]
    [InlineData("1", "2")]
    [InlineData("9", "10")]
    [InlineData("09", "10")]
    [InlineData("007", "008")]
    [InlineData("S9", "S10")]
    [InlineData("12A", "12B")]
    [InlineData("A", "B")]
    [InlineData("Z", "AA")]
    [InlineData("az", "ba")]
    [InlineData("", "1")]
    [InlineData("  4 ", "5")]
    [InlineData("1-", "1-1")]
    public void Increment(string input, string expected) => Assert.Equal(expected, SlateFormat.Increment(input));

    [Theory]
    [InlineData("C", "A")]
    [InlineData("c", "a")]
    [InlineData("4", "1")]
    [InlineData("12A", "1")]
    [InlineData("", "1")]
    public void First(string input, string expected) => Assert.Equal(expected, SlateFormat.First(input));

    [Theory]
    [InlineData(23.976, "23.976")]
    [InlineData(24, "24")]
    [InlineData(29.97, "29.97")]
    public void Fps_text(double fps, string expected) => Assert.Equal(expected, SlateFormat.Fps(fps));
}

public class CsvTests
{
    [Fact]
    public void Builds_header_and_rows_in_time_order_with_escaping()
    {
        var takes = new[]
        {
            new TakeRecord { ClappedAt = new(2026, 3, 7, 10, 0, 1, 500), Show = "Night Shift", Scene = "12A", Shot = "3", Take = 2, Fps = 23.976, Notes = "Good, \"best\" one" },
            new TakeRecord { ClappedAt = new(2026, 3, 7, 9, 59, 0, 0), Scene = "12A", Shot = "3", Take = 1, Fps = 23.976, Notes = "" },
        };
        var lines = CsvExport.Build(takes).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Show,Date,Time,Timecode,TC Mode,Scene,Shot,Take,FPS,Notes", lines[0]);
        Assert.Equal(",2026.03.07,09:59:00.000,09:59:00:00,RTC,12A,3,1,23.976,", lines[1]);
        Assert.Equal("Night Shift,2026.03.07,10:00:01.500,10:00:01:12,RTC,12A,3,2,23.976,\"Good, \"\"best\"\" one\"", lines[2]);
    }

    [Fact]
    public void Logs_the_recorded_generated_timecode()
    {
        var take = new TakeRecord { ClappedAt = new(2026, 3, 7, 10, 0, 1, 500), Take = 1, Fps = 24, Timecode = "02:03:12", TimecodeMode = "GTC" };
        var lines = CsvExport.Build([take]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(",2026.03.07,10:00:01.500,02:03:12,GTC,,,1,24,", lines[1]);
    }

    [Fact]
    public void Csv_can_use_12_hour_time()
    {
        var take = new TakeRecord { ClappedAt = new(2026, 3, 7, 15, 4, 5, 6), Scene = "1", Shot = "1", Take = 1, Fps = 24 };
        var row = CsvExport.Build([take], use24Hour: false).Split("\r\n")[1];
        Assert.Equal(",2026.03.07,03:04:05.006 PM,15:04:05:00,RTC,1,1,1,24,", row);
    }

    [Theory]
    [InlineData("=SUM(A1)", "'=SUM(A1)")]
    [InlineData("-5", "-5")]
    [InlineData("line1\nline2", "\"line1\nline2\"")]
    public void Escape(string input, string expected) => Assert.Equal(expected, CsvExport.Escape(input));

    [Fact]
    public void Bytes_start_with_utf8_bom() =>
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, CsvExport.BuildBytes([])[..3]);
}

public class WavTests
{
    [Fact]
    public void Clap_is_valid_wav_with_loud_transient()
    {
        var wav = WavSynth.Clap();
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        // Peak should land in the first 20 ms (sharp attack for sync).
        int peakIndex = 0; int peak = 0;
        for (int i = 44; i + 1 < wav.Length; i += 2)
        {
            int v = Math.Abs((int)BitConverter.ToInt16(wav, i));
            if (v > peak) { peak = v; peakIndex = (i - 44) / 2; }
        }
        Assert.True(peak > 30000);
        Assert.True(peakIndex < WavSynth.SampleRate / 50, $"peak at sample {peakIndex}");
    }
}
