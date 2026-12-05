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

    // Display helpers (not persisted meaningfully, but harmless if serialized).
    public string DateText => SlateFormat.Date(ClappedAt);
    public string TimeText => SlateFormat.Time(ClappedAt, SlateFormat.DisplayUse24Hour);
    public string DateAndShowText => string.IsNullOrWhiteSpace(Show) ? DateText : $"{DateText} · {Show}";
    public string TimecodeText => SlateFormat.Timecode(ClappedAt, Fps);
    public string FpsText => SlateFormat.Fps(Fps);
}
