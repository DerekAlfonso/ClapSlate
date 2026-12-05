using System.Globalization;
using ClapSlate.Core;
using ClapSlate.Services;

namespace ClapSlate.Views;

public enum SlateState { Ready, Counting, Holding }

/// <summary>State and numbering logic for the slate screen.</summary>
public sealed class SlateViewModel : ObservableObject
{
    readonly TakeLogService _log;

    public SlateViewModel(SettingsService settings, TakeLogService log)
    {
        Settings = settings;
        _log = log;
        _showTitle = settings.ShowTitle;
        _scene = settings.Scene;
        _shot = settings.Shot;
        _take = settings.Take.ToString(CultureInfo.InvariantCulture);
        _fpsText = SlateFormat.Fps(settings.Fps);
        _notes = settings.Notes;
        if (!FrameRateOptions.Contains(_fpsText)) FrameRateOptions.Add(_fpsText);
        Tick(DateTime.Now);
    }

    public SettingsService Settings { get; }

    public List<string> FrameRateOptions { get; } = SlateFormat.CommonFrameRates.Select(SlateFormat.Fps).ToList();

    // ---- State ----
    SlateState _state = SlateState.Ready;
    public SlateState State
    {
        get => _state;
        set
        {
            if (!SetProperty(ref _state, value)) return;
            OnPropertyChanged(nameof(IsReady));
            OnPropertyChanged(nameof(IsCounting));
            OnPropertyChanged(nameof(IsHolding));
            OnPropertyChanged(nameof(IsLocked));
            OnPropertyChanged(nameof(BoardStroke));
            OnPropertyChanged(nameof(ShowGtcControls));
        }
    }
    public bool IsReady => _state == SlateState.Ready;
    public bool IsCounting => _state == SlateState.Counting;
    public bool IsHolding => _state == SlateState.Holding;
    /// <summary>Fields are read-only (shown as large labels) while counting down or holding.</summary>
    public bool IsLocked => _state != SlateState.Ready;

    /// <summary>Board outline: white while editing, amber counting down, green once clapped.</summary>
    public Color BoardStroke => _state switch
    {
        SlateState.Counting => Color.FromArgb("#FFB020"),
        SlateState.Holding => Color.FromArgb("#2BD96B"),
        _ => Color.FromArgb("#E8E8E8"),
    };

    int _countdownValue;
    public int CountdownValue
    {
        get => _countdownValue;
        set { if (SetProperty(ref _countdownValue, value)) OnPropertyChanged(nameof(CountdownColor)); }
    }

    /// <summary>Red → amber → green over the last three seconds.</summary>
    public Color CountdownColor => _countdownValue switch
    {
        1 => Color.FromArgb("#F21FAA3D"),
        2 => Color.FromArgb("#F2E08A00"),
        3 => Color.FromArgb("#F2D21F2A"),
        _ => Color.FromArgb("#F2303038"),
    };

    // ---- Slate fields (each is saved immediately, so it survives an app restart) ----
    string _showTitle;
    public string ShowTitle { get => _showTitle; set { if (SetProperty(ref _showTitle, value ?? "")) Settings.ShowTitle = _showTitle; } }

    string _scene;
    public string Scene { get => _scene; set { if (SetProperty(ref _scene, value ?? "")) Settings.Scene = _scene; } }

    string _shot;
    public string Shot { get => _shot; set { if (SetProperty(ref _shot, value ?? "")) Settings.Shot = _shot; } }

    string _take;
    public string Take
    {
        get => _take;
        set
        {
            var digits = new string((value ?? "").Where(char.IsAsciiDigit).ToArray());
            if (SetProperty(ref _take, digits) && int.TryParse(digits, out var n)) Settings.Take = n;
        }
    }
    public int TakeNumber => int.TryParse(_take, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : 1;

    string _fpsText;
    public string FpsText
    {
        get => _fpsText;
        set
        {
            if (value is null) return;
            if (SetProperty(ref _fpsText, value)) { Settings.Fps = Fps; Tick(DateTime.Now); }
        }
    }
    public double Fps => double.TryParse(_fpsText, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) && f > 0 ? f : 24;

    string _notes;
    public string Notes { get => _notes; set { if (SetProperty(ref _notes, value ?? "")) Settings.Notes = _notes; } }

    // ---- Clock ----
    string _dateText = "", _timeText = "", _timecodeText = "";
    public string DateText { get => _dateText; private set => SetProperty(ref _dateText, value); }
    public string TimeText { get => _timeText; private set => SetProperty(ref _timeText, value); }
    public string TimecodeText { get => _timecodeText; private set => SetProperty(ref _timecodeText, value); }

    // The TIME box shows one value large and the other small; tapping the box swaps them.
    string _primaryTimeText = "", _secondaryTimeText = "";
    public string PrimaryTimeText { get => _primaryTimeText; private set => SetProperty(ref _primaryTimeText, value); }
    public string SecondaryTimeText { get => _secondaryTimeText; private set => SetProperty(ref _secondaryTimeText, value); }
    public string TimeCaption => !Settings.TimecodePrimary ? "TIME  ⇅" : Settings.UseGtc ? "GTC  ⇅" : "TIMECODE  ⇅";

    /// <summary>Tap TIME: swap time of day and timecode. The choice is saved, so it survives a restart.</summary>
    public void SwapTimeDisplay()
    {
        Settings.TimecodePrimary = !Settings.TimecodePrimary;
        RefreshTimeDisplay();
    }

    /// <summary>After a change to which timecode is shown (RTC/GTC, hours) or to the GTC clock.</summary>
    public void RefreshTimeDisplay()
    {
        OnPropertyChanged(nameof(TimeCaption));
        OnPropertyChanged(nameof(GtcRunning));
        OnPropertyChanged(nameof(GtcPaused));
        OnPropertyChanged(nameof(ShowGtcControls));
        Tick(DateTime.Now);
    }

    /// <summary>The timecode in use at <paramref name="t"/> (local time): time of day, or the GTC clock.</summary>
    string CurrentTimecode(DateTime t) => Settings.UseGtc
        ? SlateFormat.GeneratedTimecode(Settings.GtcElapsedAt(t.ToUniversalTime()), Fps, Settings.GtcShowHours)
        : SlateFormat.Timecode(t, Fps);

    // ---- GTC controls (play / pause / reset icons in the TIME box) ----
    public bool GtcRunning => Settings.GtcRunning;
    public bool GtcPaused => !Settings.GtcRunning;
    /// <summary>Only while editing: hidden during the countdown and while the clap is frozen on screen (GTC keeps running).</summary>
    public bool ShowGtcControls => Settings.UseGtc && IsReady;

    public void ToggleGtc()
    {
        var now = DateTime.UtcNow;
        if (Settings.GtcRunning) Settings.PauseGtc(now); else Settings.PlayGtc(now);
        RefreshTimeDisplay();
    }

    public void ResetGtc()
    {
        Settings.ResetGtc(DateTime.UtcNow);
        RefreshTimeDisplay();
    }

    /// <summary>While holding, the clock freezes on the clap moment so it can be read on camera.</summary>
    DateTime? _frozenAt;

    public void Tick(DateTime now)
    {
        var t = _frozenAt ?? now;
        DateText = SlateFormat.Date(t);
        TimeText = SlateFormat.Time(t, Settings.Use24Hour);
        var tc = CurrentTimecode(t);
        TimecodeText = (Settings.UseGtc ? "GTC " : "TC ") + tc;
        if (Settings.TimecodePrimary)
        {
            PrimaryTimeText = tc;
            SecondaryTimeText = TimeText;
        }
        else
        {
            PrimaryTimeText = TimeText;
            SecondaryTimeText = TimecodeText;
        }
    }

    // ---- Actions ----
    public TakeRecord RecordClap(DateTime at)
    {
        // A paused GTC starts running at the instant of the clap, from the value it shows.
        if (Settings.UseGtc && !Settings.GtcRunning)
        {
            Settings.PlayGtc(at.ToUniversalTime());
            OnPropertyChanged(nameof(GtcRunning));
            OnPropertyChanged(nameof(GtcPaused));
        }
        // Freeze the clock on the clap instant so it can be read on camera, unless Settings keeps it running.
        _frozenAt = Settings.ClockRunsAfterClap ? null : at;
        Tick(at);
        if (string.IsNullOrWhiteSpace(_take)) Take = "1";
        var record = new TakeRecord
        {
            ClappedAt = at,
            Show = _showTitle.Trim(),
            Scene = _scene.Trim(),
            Shot = _shot.Trim(),
            Take = TakeNumber,
            Fps = Fps,
            Notes = _notes.Trim(),
            Timecode = CurrentTimecode(at),
            TimecodeMode = Settings.UseGtc ? "GTC" : "RTC",
        };
        _log.Add(record);
        State = SlateState.Holding;
        return record;
    }

    /// <summary>Tap anywhere: next take.</summary>
    public void NextTake() => Advance(() => Take = (TakeNumber + 1).ToString(CultureInfo.InvariantCulture));

    /// <summary>Tap SHOT: next shot, take 1.</summary>
    public void NextShot() => Advance(() => { Shot = SlateFormat.Increment(_shot); Take = "1"; });

    /// <summary>Tap SCENE: next scene, shot 1, take 1.</summary>
    public void NextScene() => Advance(() => { Scene = SlateFormat.Increment(_scene); Shot = SlateFormat.First(_shot); Take = "1"; });

    void Advance(Action change)
    {
        change();
        if (Settings.ClearNotesAfterTake) Notes = "";
        _frozenAt = null;
        State = SlateState.Ready;
        Tick(DateTime.Now);
    }
}
