namespace ClapSlate.Core;

/// <summary>One row in the take log: captured at the instant the clapper closes.</summary>
public sealed class TakeRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Local wall-clock time the sticks closed (millisecond precision).</summary>
    public DateTime ClappedAt { get; set; }

    public string Show { get; set; } = "";
    public string Scene { get; set; } = "";
    public string Shot { get; set; } = "";
    public int Take { get; set; }
    public double Fps { get; set; }
    public string Notes { get; set; } = "";

    /// <summary>The timecode on the slate at the clap, and its source ("RTC" or "GTC"). Takes logged before GTC
    /// existed have neither and fall back to time-of-day timecode.</summary>
    public string Timecode { get; set; } = "";
    public string TimecodeMode { get; set; } = "";

    // Display helpers (not persisted meaningfully, but harmless if serialized).
    public string DateText => SlateFormat.Date(ClappedAt);
    public string TimeText => SlateFormat.Time(ClappedAt, SlateFormat.DisplayUse24Hour);
    public string DateAndShowText => string.IsNullOrWhiteSpace(Show) ? DateText : $"{DateText} · {Show}";
    public string TimecodeText => string.IsNullOrEmpty(Timecode) ? SlateFormat.Timecode(ClappedAt, Fps) : Timecode;
    public string TimecodeModeText => string.IsNullOrEmpty(TimecodeMode) ? "RTC" : TimecodeMode;
    public string FpsText => SlateFormat.Fps(Fps);
}
